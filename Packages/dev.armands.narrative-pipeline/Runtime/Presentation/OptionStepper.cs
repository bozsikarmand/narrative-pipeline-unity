using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NarrativePipeline
{
    /// <summary>
    /// A settings row: left/right (keys, d-pad, stick) or submit/click change the value; up/down move between rows.
    /// One control type for every setting keeps keyboard and controller use simple.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Option Stepper")]
    public sealed class OptionStepper : Selectable, ISubmitHandler, IPointerClickHandler
    {
        [SerializeField] TMP_Text label;
        [SerializeField] TMP_Text valueText;

        string[] options = Array.Empty<string>();

        public int Index { get; private set; }
        public int Count => options.Length;
        public TMP_Text Label => label;
        public TMP_Text ValueText => valueText;
        public event Action<int> Changed;

        public void Configure(TMP_Text labelText, TMP_Text value)
        {
            label = labelText; valueText = value;
        }

        public void SetOptions(string labelText, string[] values, int index)
        {
            options = values ?? Array.Empty<string>();
            if (label) label.text = labelText;
            SetIndex(index, notify: false);
        }

        public void Step(int delta)
        {
            if (options.Length == 0 || !IsInteractable()) return;
            SetIndex(((Index + delta) % options.Length + options.Length) % options.Length, notify: true);
        }

        void SetIndex(int index, bool notify)
        {
            Index = options.Length == 0 ? 0 : Mathf.Clamp(index, 0, options.Length - 1);
            if (valueText) valueText.text = options.Length == 0 ? string.Empty : $"‹  {options[Index]}  ›";
            if (notify) Changed?.Invoke(Index);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left) { Step(-1); eventData.Use(); }
            else if (eventData.moveDir == MoveDirection.Right) { Step(1); eventData.Use(); }
            else base.OnMove(eventData);
        }

        public void OnSubmit(BaseEventData eventData) => Step(1);

        public void OnPointerClick(PointerEventData eventData) =>
            Step(eventData.button == PointerEventData.InputButton.Right ? -1 : 1);
    }
}
