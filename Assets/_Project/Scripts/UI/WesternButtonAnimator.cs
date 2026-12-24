using Dustland.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Dustland.UI
{
    /// <summary>
    /// Provides subtle cinematic Western hover/selection scale, brass glow sprite swap,
    /// text highlight, and tactile audio feedback for menu buttons.
    /// </summary>
    public class WesternButtonAnimator : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Image targetBackground;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite hoverSprite;
        [SerializeField] private TMP_Text labelText;
        [SerializeField] private Color normalTextColor = new Color(0.95f, 0.88f, 0.74f, 1f);
        [SerializeField] private Color hoverTextColor = new Color(1.0f, 0.96f, 0.84f, 1f);
        [SerializeField] private float hoverScale = 1.0f;
        [SerializeField] private float pressScale = 1.0f;
        [SerializeField] private float animSpeed = 12f;

        private Vector3 _baseScale;
        private Vector3 _targetScale;
        private bool _isHovered;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _targetScale = _baseScale;
            if (targetBackground == null) targetBackground = GetComponent<Image>();
            if (labelText == null) labelText = GetComponentInChildren<TMP_Text>();
            ApplyVisualState(false);
        }

        private void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, 1f - Mathf.Exp(-animSpeed * Time.unscaledDeltaTime));
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            _targetScale = _baseScale * hoverScale;
            ApplyVisualState(true);
            GameManager.Instance?.Audio?.PlayUiHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _targetScale = _baseScale;
            ApplyVisualState(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _targetScale = _baseScale * pressScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _targetScale = _isHovered ? _baseScale * hoverScale : _baseScale;
        }

        public void OnSelect(BaseEventData eventData)
        {
            _targetScale = _baseScale * hoverScale;
            ApplyVisualState(true);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _targetScale = _baseScale;
            ApplyVisualState(false);
        }

        private void ApplyVisualState(bool highlighted)
        {
            if (targetBackground != null)
            {
                if (highlighted && hoverSprite != null) targetBackground.sprite = hoverSprite;
                else if (!highlighted && normalSprite != null) targetBackground.sprite = normalSprite;
            }

            if (labelText != null)
            {
                labelText.color = highlighted ? hoverTextColor : normalTextColor;
            }
        }
    }
}
