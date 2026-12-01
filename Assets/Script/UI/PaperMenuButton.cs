using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ThatGameJam.UI
{
    /// <summary>Shows the paper ticket for pointer hover or keyboard selection.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class PaperMenuButton : MonoBehaviour, IPointerEnterHandler,
        IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private Button _button;
        private Image _art;
        private Text _label;
        private Color _normalText, _selectedText, _disabledText;
        private bool _hovered, _selected;

        public void Initialize(Image art, Text label, Color normalText,
            Color selectedText, Color disabledText)
        {
            _button = GetComponent<Button>();
            _button.transition = Selectable.Transition.None;
            _art = art;
            _label = label;
            _normalText = normalText;
            _selectedText = selectedText;
            _disabledText = disabledText;
            _selected = EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == gameObject;
            Refresh();
        }

        public void Refresh()
        {
            if (_art == null || _label == null || _button == null) return;
            bool active = _button.interactable && (_hovered || _selected);
            _art.color = active ? Color.white : Color.clear;
            _label.color = !_button.interactable ? _disabledText :
                active ? _selectedText : _normalText;
        }

        private void OnEnable()
        {
            _selected = EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == gameObject;
            Refresh();
        }

        private void OnDisable() { _hovered = _selected = false; }
        public void OnPointerEnter(PointerEventData eventData) { _hovered = true; Refresh(); }
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; Refresh(); }
        public void OnSelect(BaseEventData eventData) { _selected = true; Refresh(); }
        public void OnDeselect(BaseEventData eventData) { _selected = false; Refresh(); }
    }
}
