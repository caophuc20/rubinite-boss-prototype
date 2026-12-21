using UnityEngine;
using UnityEngine.UI;

/// <summary>Floating world-space damage text: rises 0.9 units over 0.9 s (unscaled), fades, then destroys itself.</summary>
public class DamageNumber : MonoBehaviour
{
    const float Life = 0.9f;
    const float Rise = 0.9f;

    Text text;
    Shadow shadow;
    Color color;
    Vector3 start;
    float t;

    static Font font;

    public static DamageNumber Spawn(Vector2 pos, string text, Color color, float scale = 1f)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject("DamageNumber", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.position = new Vector3(pos.x + Random.Range(-0.25f, 0.25f), pos.y, 0f);
        rt.localScale = Vector3.one * 0.01f * scale;
        rt.sizeDelta = new Vector2(400f, 120f);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 110;

        var textGo = new GameObject("Text", typeof(RectTransform));
        var trt = (RectTransform)textGo.transform;
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        var t = textGo.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = 36;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = textGo.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);

        var dn = go.AddComponent<DamageNumber>();
        dn.text = t;
        dn.shadow = sh;
        dn.color = color;
        dn.start = rt.position;
        return dn;
    }

    public string Label => text != null ? text.text : null;

    void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / Life);
        transform.position = start + Vector3.up * (Rise * (1f - (1f - k) * (1f - k)));
        float a = k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f;
        var c = color; c.a = color.a * a;
        if (text != null) text.color = c;
        if (shadow != null) { var s = shadow.effectColor; s.a = 0.85f * a; shadow.effectColor = s; }
        if (k >= 1f) Destroy(gameObject);
    }
}
