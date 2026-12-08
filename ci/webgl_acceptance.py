# /// script
# requires-python = ">=3.11"
# dependencies = ["playwright>=1.49"]
# ///
"""Plays the WebGL build in a browser with the keyboard only: every ending of every story, in every language.

The page is opened with ``?trace``, so the demo writes what is on screen to the console (``PlaythroughTrace``). The
paths come from the playthrough report (``artifacts/playthrough.md``, written by ``PlaythroughChecks``) and the
expected text from the PO catalogs: every line and choice on screen must be the catalog's text in the language
chosen. Any error in the console fails the run. A screenshot of every ending's last line, of the story menu and of
the settings menu goes to ``--out``, for a person to look over.

Exit code 0 when everything passed, 1 on a failure, 2 on bad input.
"""

from __future__ import annotations

import argparse
import functools
import http.server
import json
import re
import subprocess
import sys
import threading
import time
from pathlib import Path

from playwright.sync_api import Page, sync_playwright

ROOT = Path(__file__).resolve().parent.parent
PREFIX = "[trace] "
SETTINGS_DOWN_TO_LANGUAGE = 3  # the settings menu's controls above Language, as in BootScenePlaythroughTests


class Failure(Exception):
    pass


def read_report(report: Path) -> dict[str, list[tuple[str, list[str]]]]:
    """Story id (file name) -> [(ending, choice keys of its shortest path)], from the playthrough report."""
    stories: dict[str, list[tuple[str, list[str]]]] = {}
    endings = None
    for line in report.read_text(encoding="utf-8").splitlines():
        if m := re.match(r"## .*?([^/]+)\.ink$", line):
            endings = stories.setdefault(m.group(1), [])
        elif endings is not None and (m := re.match(r"\| (\S+) \| \d+ \| (.*) \|$", line)):
            endings.append((m.group(1), [k for k in m.group(2).split(" > ") if k]))
    return stories


def _unquote(s: str) -> str:
    return re.sub(r'\\(.)', lambda m: {"n": "\n", "t": "\t"}.get(m.group(1), m.group(1)), s)


def read_po(path: Path) -> dict[str, dict[str, str]]:
    """Key (msgctxt) -> {"en": msgid, "<lang>": msgstr}; a fuzzy or empty translation is left out (not imported)."""
    lang = path.stem
    entries: dict[str, dict[str, str]] = {}
    for block in path.read_text(encoding="utf-8").split("\n\n"):
        fields: dict[str, str] = {}
        field = None
        for line in block.splitlines():
            if m := re.match(r'^(msgctxt|msgid|msgstr) "(.*)"$', line):
                field = m.group(1)
                fields[field] = _unquote(m.group(2))
            elif field and (m := re.match(r'^"(.*)"$', line)):
                fields[field] += _unquote(m.group(1))
            elif not line.startswith("#"):
                field = None
        if "msgctxt" not in fields:
            continue
        entry = {"en": fields.get("msgid", "")}
        if fields.get("msgstr") and not re.search(r"^#,.*\bfuzzy\b", block, re.M):
            entry[lang] = fields["msgstr"]
        entries[fields["msgctxt"]] = entry
    return entries


def expected_text(catalogs: dict[str, dict[str, str]], key: str | None, locale: str) -> str | None:
    """What the screen must show for a key, or None when it cannot be known here (a variable in the line)."""
    entry = catalogs.get(key or "")
    if not entry:
        return None
    text = entry.get(locale, entry["en"])
    return None if "{" in text else text


def serve(directory: Path) -> tuple[http.server.ThreadingHTTPServer, str]:
    class Quiet(http.server.SimpleHTTPRequestHandler):
        def log_message(self, *args):
            pass

    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Quiet, directory=str(directory)))
    threading.Thread(target=server.serve_forever, daemon=True).start()
    return server, f"http://127.0.0.1:{server.server_port}/"


class Player:
    """Reads the trace from the console and presses keys like a reader. The trace is written by Unity's
    JsonUtility, which writes a null string as "" and a null array as []."""

    def __init__(self, page: Page, timeout: float, out: Path):
        self.page, self.timeout, self.out = page, timeout, out
        self.states: list[dict] = []
        self.errors: list[str] = []
        page.on("console", self._console)
        page.on("pageerror", lambda e: self.errors.append(f"page error: {e}"))

    def _console(self, msg) -> None:
        text = msg.text
        if msg.type == "error" or "Exception" in text:
            self.errors.append(text.splitlines()[0] if text else msg.type)
        if (i := text.find(PREFIX)) >= 0:
            self.states.append(json.loads(text[i + len(PREFIX):].splitlines()[0]))

    @property
    def now(self) -> dict:
        return self.states[-1] if self.states else {}

    def wait(self, what: str, pred, since: int = 0, timeout: float | None = None) -> dict:
        """Waits until a state logged after ``since`` is on screen and satisfies ``pred``."""
        until = time.monotonic() + (timeout or self.timeout)
        while time.monotonic() < until:
            if self.errors:
                raise Failure(f"error in the console while waiting for {what}: {self.errors[0]}")
            if len(self.states) > since and pred(self.now):
                return self.now
            self.page.wait_for_timeout(50)
        raise Failure(f"timed out waiting for {what}; on screen: {json.dumps(self.now, ensure_ascii=False)}")

    def press(self, key: str, what: str, pred=lambda s: True) -> dict:
        since = len(self.states)
        self.page.keyboard.down(key)
        self.page.wait_for_timeout(60)
        self.page.keyboard.up(key)
        state = self.wait(what, pred, since)
        # A screen ignores a key until the one that opened it is released; give the release a few frames, as a
        # reader's hand does, before the next key.
        self.page.wait_for_timeout(150)
        return state

    def pick(self, index: int, what: str) -> None:
        """Moves the selection to button ``index`` with the arrow keys and presses Enter."""
        for _ in range(10):
            selected = self.now.get("selectedButton", -1)
            if selected == index:
                break
            self.press("ArrowUp" if selected > index else "ArrowDown", f"selection to move ({what})")
        else:
            raise Failure(f"cannot select button {index} for {what}; on screen: {self.now}")
        before = self.now
        self.press("Enter", what, lambda s: s["mode"] != before["mode"] or s.get("key") != before.get("key"))


def play(player: Player, catalogs, story: str, ending: str, path: list[str], locale: str, out: Path) -> int:
    """Plays one path to its ending and checks every line and choice on screen. Returns the lines checked."""
    checked = 0
    steps = list(path)
    seen_key = None
    for _ in range(1000):
        s = player.now
        if s["mode"] in ("line", "choices") and s.get("key") != seen_key:
            seen_key = s.get("key")
            if s.get("table") != locale and locale != "en":
                raise Failure(f"{seen_key}: dialogue table is {s.get('table')!r}, not {locale!r}")
            want = expected_text(catalogs, seen_key, locale)
            if want is not None:
                if s.get("text") != want:
                    raise Failure(f"{seen_key} [{locale}] shows {s.get('text')!r}, expected {want!r}")
                checked += 1
            if s.get("ending"):
                player.page.screenshot(path=str(out / f"{locale}-{story}-{s['ending']}.png"))
        if s["mode"] == "end":
            if steps:
                raise Failure(f"{story}: ended at {s.get('ending')!r} with choices left: {steps}")
            if s.get("ending") != ending:
                raise Failure(f"{story}: reached ending {s.get('ending')!r}, expected {ending!r}")
            return checked
        if s["mode"] == "choices":
            for key, label in zip(s["choices"], s["buttons"], strict=False):
                want = expected_text(catalogs, key, locale)
                if want is not None and label != want:
                    raise Failure(f"choice {key} [{locale}] shows {label!r}, expected {want!r}")
                checked += want is not None
            if not steps:
                raise Failure(f"{story}: choices {s['choices']} on screen, but the path to {ending} is done")
            key = steps.pop(0)
            if key not in s["choices"]:
                raise Failure(f"choice {key} is not on screen (shown: {s['choices']})")
            player.pick(s["choices"].index(key), f"choice {key}")
        elif s["mode"] == "typing":
            # A reader in a hurry: the first Space shows the whole line at once.
            player.press("Space", "the line in full",
                         lambda n, s=s: n.get("key") != s.get("key") or n["mode"] != "typing")
        elif s["mode"] == "line":
            player.press("Space", "the next line", lambda n, s=s: n.get("key") != s.get("key") or n["mode"] != "line")
        else:
            raise Failure(f"{story}: unexpected screen {s}")
    raise Failure(f"{story}: no ending after 1000 steps")


def switch_language(player: Player, locale: str) -> None:
    """Esc, down to Language, right until the language is set, Esc: as a reader does."""
    player.press("Escape", "the settings menu", lambda s: s["mode"] == "settings")
    for _ in range(SETTINGS_DOWN_TO_LANGUAGE):
        player.press("ArrowDown", "the next setting")
    for _ in range(10):
        if player.now.get("locale") == locale:
            break
        player.press("ArrowRight", "the next language")
    else:
        raise Failure(f"language {locale!r} not offered in the settings menu")
    player.page.screenshot(path=str(player.out / f"{locale}-settings.png"))
    player.press("Escape", "the settings menu to close", lambda s: s["mode"] != "settings")
    player.wait(f"the {locale} dialogue table", lambda s: s.get("table") == locale)


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--url", help="page to test (default: serve --build locally)")
    ap.add_argument("--build", type=Path, default=ROOT / "builds/WebGL/NarrativePipelineDemo")
    ap.add_argument("--report", type=Path, default=ROOT / "artifacts/playthrough.md")
    ap.add_argument("--localization", type=Path, default=ROOT / "localization")
    ap.add_argument("--locales", default="en,hu", help="languages to play, in order (default: en,hu)")
    ap.add_argument("--out", type=Path, default=ROOT / "artifacts/webgl")
    ap.add_argument("--timeout", type=float, default=30.0, help="seconds to wait for one step (default 30)")
    ap.add_argument("--headed", action="store_true", help="show the browser")
    ap.add_argument("--install-browser", action="store_true", help="download its Chromium, then exit")
    args = ap.parse_args(argv)

    if args.install_browser:
        return subprocess.run([sys.executable, "-m", "playwright", "install", "chromium"], check=False).returncode

    if not args.report.exists():
        print(f"webgl-acceptance: {args.report} is missing; run PlaythroughChecks first", file=sys.stderr)
        return 2
    paths = read_report(args.report)
    catalogs: dict[str, dict[str, str]] = {}
    locales = args.locales.split(",")
    for story in paths:
        for po in sorted((args.localization / story).glob("*.po")):
            for key, entry in read_po(po).items():
                catalogs.setdefault(key, {}).update(entry)
    if not paths or not catalogs:
        print("webgl-acceptance: no stories in the report or no catalogs", file=sys.stderr)
        return 2

    server = None
    url = args.url
    if not url:
        if not (args.build / "index.html").exists():
            print(f"webgl-acceptance: no WebGL build in {args.build}; build it first or pass --url", file=sys.stderr)
            return 2
        server, url = serve(args.build)
    url += ("&" if "?" in url else "?") + "trace"
    args.out.mkdir(parents=True, exist_ok=True)

    started = time.monotonic()
    played = checked = 0
    try:
        with sync_playwright() as p:
            browser = p.chromium.launch(headless=not args.headed,
                                        args=["--use-angle=swiftshader", "--enable-unsafe-swiftshader"])
            page = browser.new_page(viewport={"width": 1280, "height": 720})
            player = Player(page, args.timeout, args.out)
            page.goto(url)
            player.wait("the story menu", lambda s: s.get("mode") == "menu", timeout=180)
            page.locator("canvas").first.focus()
            if not player.now.get("table"):
                player.wait("the dialogue table", lambda s: bool(s.get("table")))
            for locale in locales:
                if player.now.get("locale") != locale:
                    switch_language(player, locale)
                for story, endings in paths.items():
                    if player.now["mode"] == "end":
                        player.pick(1, "Choose another story")
                    player.wait("the story menu", lambda s: s["mode"] == "menu")
                    page.screenshot(path=str(args.out / f"{locale}-menu.png"))
                    ids = player.now.get("stories") or []
                    if story not in ids:
                        raise Failure(f"story {story} is not in the menu ({ids})")
                    player.pick(ids.index(story), f"story {story}")
                    for e, (ending, path) in enumerate(endings):
                        if e > 0:
                            player.pick(0, "Play again")
                        player.wait(f"{story} to start", lambda s: s["mode"] in ("typing", "line", "choices"))
                        checked += play(player, catalogs, story, ending, path, locale, args.out)
                        played += 1
                        print(f"  {locale} {story}: {ending}", flush=True)
            browser.close()
    except Failure as e:
        print(f"webgl-acceptance: FAILED: {e}", file=sys.stderr)
        return 1
    finally:
        if server:
            server.shutdown()
    print(f"webgl-acceptance: {played} ending(s) played in {', '.join(locales)}; {checked} line(s) and choice(s) "
          f"checked on screen; {time.monotonic() - started:.0f} s; screenshots in {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
