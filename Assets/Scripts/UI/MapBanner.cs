using UnityEngine;
using UnityEngine.UI;

/// <summary>Map title banner shown on scene entry: fade in 0.4 s, hold 2 s, fade out 0.6 s (unscaled time).</summary>
public class MapBanner : MonoBehaviour
{
    public CanvasGroup group;
    public Text title;
    public Text sub;
    public Image underline;

    public float fadeIn = 0.4f;
    public float hold = 2f;
    public float fadeOut = 0.6f;

    // Per-frame step is capped so a scene-load hitch (first frames of play or travel) does not skip the banner.
    const float MaxStep = 0.05f;

    float elapsed = -1f; // < 0: hidden

    public float Alpha => group != null ? group.alpha : 0f;

    void Awake()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (group != null) group.alpha = 0f;
    }

    public void Show(string titleText, string subText = null)
    {
        if (title != null) title.text = titleText;
        if (sub != null)
        {
            sub.text = subText ?? "";
            sub.gameObject.SetActive(!string.IsNullOrEmpty(subText));
        }
        elapsed = 0f;
    }

    void Update()
    {
        if (group == null) return;
        if (elapsed < 0f) { group.alpha = 0f; return; }
        elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        float t = elapsed;
        float a;
        if (t > fadeIn + hold + fadeOut) { a = 0f; elapsed = -1f; }
        else if (t < fadeIn) a = t / fadeIn;
        else if (t < fadeIn + hold) a = 1f;
        else a = 1f - (t - fadeIn - hold) / fadeOut;
        group.alpha = a;
    }
}
