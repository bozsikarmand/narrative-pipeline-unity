using UnityEngine;
using UnityEngine.EventSystems;

namespace NarrativePipeline
{
    /// <summary>
    /// A click on this graphic (a full-screen backdrop, or the dialogue box) advances the dialogue. Deliberately not a
    /// Selectable: it never takes keyboard focus, so Enter cannot advance twice.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Click To Advance")]
    public sealed class ClickToAdvance : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] DialoguePresenter presenter;

        public DialoguePresenter Presenter { get => presenter; set => presenter = value; }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && presenter != null) presenter.Submit();
        }
    }
}
