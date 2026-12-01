using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Utilitários para montar UI (uGUI + TextMeshPro) por código nos Canvas World Space do jogo
/// (Configurações, Hall da Fama). Coordenadas "Left" partem do canto superior esquerdo do pai
/// (x para a direita, y negativo para baixo), em pixels do Canvas.
/// </summary>
public static class VRUI
{
    public static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
    public static readonly Color FrameColor = new Color(1f, 0.8f, 0.25f, 1f);
    public static readonly Color PanelColor = new Color(0.04f, 0.06f, 0.14f, 1f);
    public static readonly Color FieldColor = new Color(0.12f, 0.15f, 0.28f, 1f);
    public static readonly Color FieldSelectedColor = new Color(0.22f, 0.3f, 0.6f, 1f);
    public static readonly Color KeyColor = new Color(0.2f, 0.24f, 0.38f, 1f);
    public static readonly Color OnColor = new Color(0.1f, 0.55f, 0.2f, 1f);
    public static readonly Color OffColor = new Color(0.45f, 0.12f, 0.12f, 1f);
    public static readonly Color Blue = new Color(0.15f, 0.35f, 0.75f, 1f);
    public static readonly Color TabColor = new Color(0.14f, 0.18f, 0.32f, 1f);

    /// <summary>Sprite (bordas arredondadas) e fonte usados pelos botões; definidos por quem monta a UI.</summary>
    public static Sprite ButtonSprite;
    public static TMP_FontAsset Font;

    public static GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return go;
    }

    public static void Stretch(GameObject go, float margin)
    {
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(margin, margin);
        rt.offsetMax = new Vector2(-margin, -margin);
    }

    public static void PlaceLeft(GameObject go, Vector2 topLeft, Vector2 size)
    {
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = topLeft;
        rt.sizeDelta = size;
    }

    public static void PlaceTop(GameObject go, Vector2 topCenter, Vector2 size)
    {
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = topCenter;
        rt.sizeDelta = size;
    }

    public static void PlaceBottom(GameObject go, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>Moldura dourada + fundo escuro ocupando todo o pai.</summary>
    public static GameObject Frame(Transform parent, string name)
    {
        var root = NewUI(name, parent);
        Stretch(root, 0);
        var frame = root.AddComponent<Image>();
        frame.sprite = ButtonSprite;
        frame.type = ButtonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        frame.color = FrameColor;

        var bg = NewUI("Panel", root.transform);
        Stretch(bg, 8);
        bg.AddComponent<Image>().color = PanelColor;
        return root;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, FontStyles style,
                                       TextAlignmentOptions align, Color color)
    {
        var go = NewUI(name, parent);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (Font != null) tmp.font = Font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    public static Button Button(Transform parent, string name, string label, float size, Color color, UnityAction onClick)
    {
        var go = NewUI(name, parent);
        var img = go.AddComponent<Image>();
        img.sprite = ButtonSprite;
        img.type = ButtonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;

        var b = go.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock colors = b.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 0.75f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        colors.selectedColor = Color.white;
        b.colors = colors;
        if (onClick != null) b.onClick.AddListener(onClick);

        var t = Text(go.transform, "Label", label, size, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        Stretch(t.gameObject, 4);
        return b;
    }

    public static void SetButtonColor(Button b, Color c) => b.GetComponent<Image>().color = c;

    public static void SetButtonLabel(Button b, string text) =>
        b.GetComponentInChildren<TextMeshProUGUI>(true).text = text;

    /// <summary>Coloca um Canvas World Space na frente da cabeça (só o giro horizontal), virado para o jogador.</summary>
    public static void PlaceInFrontOfHead(Transform t, float distance, float heightOffset)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Transform head = cam.transform;
        Vector3 forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = head.up;
        forward.y = 0f;
        forward.Normalize();
        t.position = head.position + forward * distance + Vector3.up * heightOffset;
        t.rotation = Quaternion.LookRotation(forward, Vector3.up);
    }

    /// <summary>Formata segundos como mm:ss.</summary>
    public static string FormatTime(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";
}
