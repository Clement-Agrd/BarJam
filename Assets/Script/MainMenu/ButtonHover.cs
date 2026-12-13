using UnityEngine;
using UnityEngine.EventSystems;
public class ButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float transitionSpeed = 10f;

    private Vector3 initialScale;
    private Vector3 targetScale;

    private void Start()
    {
        initialScale = transform.localScale;
        targetScale = initialScale;
    }

    private void Update()
    {
        transform.localScale = Vector3.Lerp(
            transform.localScale,
            targetScale,
            Time.unscaledDeltaTime * transitionSpeed
        );
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Debug.Log("Souris entrée sur : " + gameObject.name);
        targetScale = initialScale * hoverScale;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Debug.Log("Souris sortie de : " + gameObject.name);
        targetScale = initialScale;
    }
}
