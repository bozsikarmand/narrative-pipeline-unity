using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NarrativePipeline
{
    /// <summary>
    /// A thick, clearly visible frame on the selected control, for keyboard and controller users.
    /// Pointer hover selects the control too, so mouse and keyboard focus are always the same.
    /// </summary>
    [RequireComponent(typeof(Outline))]
    [AddComponentMenu("Narrative Pipeline/Selection Outline")]
    public sealed class SelectionOutline : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
    {
        Outline outline;

        Outline Frame => outline ? outline : outline = GetComponent<Outline>();

        public Color Color
        {
            get => Frame.effectColor;
            set => Frame.effectColor = value;
        }

        void OnEnable()
        {
            Frame.enabled = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        }

        public void OnSelect(BaseEventData eventData) => Frame.enabled = true;

        public void OnDeselect(BaseEventData eventData) => Frame.enabled = false;

        public void OnPointerEnter(PointerEventData eventData)
        {
            var selectable = GetComponent<Selectable>();
            if (selectable != null && selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
}
