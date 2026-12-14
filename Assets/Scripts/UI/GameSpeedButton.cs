using TMPro;
using UnityEngine;

[RequireComponent(typeof(UnityEngine.UI.Button))]
public sealed class GameSpeedButton : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    private UnityEngine.UI.Button button;
    private bool accelerated;

    private void Awake() => button = GetComponent<UnityEngine.UI.Button>();

    private void OnEnable()
    {
        button.onClick.AddListener(ToggleSpeed);
        Refresh();
    }

    private void ToggleSpeed()
    {
        accelerated = !accelerated;
        Time.timeScale = accelerated ? 2f : 1f;
        Refresh();
    }

    private void Refresh()
    {
        label.text = accelerated ? "2배속  ON" : "2배속  OFF";
        label.color = accelerated ? new Color32(12, 33, 38, 255) : new Color32(224, 245, 246, 255);
        button.targetGraphic.color = accelerated ? new Color32(94, 229, 202, 255) : new Color32(28, 58, 68, 255);
    }

    private void OnDisable()
    {
        button.onClick.RemoveListener(ToggleSpeed);
        if (accelerated && Time.timeScale == 2f) Time.timeScale = 1f;
        accelerated = false;
    }
}
