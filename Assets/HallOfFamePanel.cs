using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Painel de vitória (World Space) com o Hall da Fama:
///  1. Mostra o tempo e pede o nome do jogador num teclado na tela (laser + gatilho;
///     no Editor também pelo teclado do PC).
///  2. Ao confirmar, salva no Hall da Fama e mostra o ranking com o resultado destacado,
///     e o botão "Jogar de novo" (usa o ButtonRestart/GameController da cena).
/// </summary>
public class HallOfFamePanel : MonoBehaviour
{
    /// <summary>Verdadeiro enquanto o jogador digita o nome (o teclado do PC não abre o menu de ajuda).</summary>
    public static bool IsTyping { get; private set; }

    public float distance = 0.85f;
    public float heightOffset = -0.05f;

    int seconds;
    int npcs;
    GameObject restartButtonSource;
    string playerName = "";
    bool nameStage = true;
    float shownAt;

    GameObject namePage, rankingPage;
    TextMeshProUGUI nameText, rankingText, rankingTitle;

    public static HallOfFamePanel Show(int elapsedSeconds, int npcCount, GameObject restartButton)
    {
        var go = new GameObject("Hall da Fama (World Space)", typeof(RectTransform));
        var panel = go.AddComponent<HallOfFamePanel>();
        panel.seconds = elapsedSeconds;
        panel.npcs = npcCount;
        panel.restartButtonSource = restartButton;
        panel.Build();
        return panel;
    }

    void Build()
    {
        if (VRUI.Font == null) VRUI.Font = TMP_Settings.defaultFontAsset;
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) gameObject.layer = uiLayer;

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 30;
        gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
        gameObject.AddComponent<GraphicRaycaster>();              // mouse no Editor
        gameObject.AddComponent<TrackedDeviceGraphicRaycaster>(); // laser dos controles

        var rt = (RectTransform)transform;
        rt.sizeDelta = new Vector2(1000, 860);
        rt.localScale = Vector3.one * 0.001f;
        VRUI.PlaceInFrontOfHead(transform, distance, heightOffset);

        VRUI.Frame(transform, "Frame");

        var title = VRUI.Text(transform, "Title", "Parabéns! Você venceu o dragão!", 44, FontStyles.Bold,
                              TextAlignmentOptions.Center, VRUI.Gold);
        bool secret = CountdownTimer.FoundSecretFloor;
        // Com a linha da passagem secreta, título e info sobem um pouco para caber acima da página
        VRUI.PlaceTop(title.gameObject, new Vector2(0, secret ? -40 : -50), new Vector2(920, 64));

        int rank = HallOfFame.RankFor(seconds);
        string rankInfo = rank > 0 ? $"  •  <color=#80ff80>{rank}º lugar no Hall da Fama!</color>" : "";
        var info = VRUI.Text(transform, "Info", $"Tempo: <b>{VRUI.FormatTime(seconds)}</b>  •  NPCs: <b>{npcs}</b>{rankInfo}",
                             28, FontStyles.Normal, TextAlignmentOptions.Center, Color.white);
        VRUI.PlaceTop(info.gameObject, new Vector2(0, secret ? -88 : -110), new Vector2(920, 50));

        if (secret)
        {
            var secretText = VRUI.Text(transform, "SecretPassage", "Você encontrou a passagem secreta!",
                                       26, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.75f, 0.55f, 1f));
            VRUI.PlaceTop(secretText.gameObject, new Vector2(0, -128), new Vector2(920, 34));
        }

        BuildNamePage();
        BuildRankingPage();

        playerName = HallOfFame.LastName;
        RefreshName();
        namePage.SetActive(true);
        rankingPage.SetActive(false);

        // Desenha por cima das paredes, como o HUD (shaders da cena)
        UIAlwaysOnTop hudOnTop = FindAnyObjectByType<UIAlwaysOnTop>();
        if (hudOnTop != null)
        {
            var onTop = gameObject.AddComponent<UIAlwaysOnTop>();
            onTop.uiShader = hudOnTop.uiShader;
            onTop.tmpOverlayShader = hudOnTop.tmpOverlayShader;
            onTop.tmpMobileOverlayShader = hudOnTop.tmpMobileOverlayShader;
        }

        if (DialogueManager.Instance != null) DialogueManager.Instance.ClearMessages();
        shownAt = Time.unscaledTime;
    }

    void BuildNamePage()
    {
        namePage = VRUI.NewUI("Name Page", transform);
        VRUI.Stretch(namePage, 0);
        Transform p = namePage.transform;

        var label = VRUI.Text(p, "Prompt", "Digite seu nome para o Hall da Fama:", 28, FontStyles.Bold,
                              TextAlignmentOptions.Center, Color.white);
        VRUI.PlaceTop(label.gameObject, new Vector2(0, -170), new Vector2(900, 44));

        var field = VRUI.NewUI("Name Field", p);
        var fieldImg = field.AddComponent<Image>();
        fieldImg.sprite = VRUI.ButtonSprite;
        fieldImg.type = VRUI.ButtonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        fieldImg.color = VRUI.FieldSelectedColor;
        fieldImg.raycastTarget = false;
        VRUI.PlaceTop(field, new Vector2(0, -235), new Vector2(620, 70));
        nameText = VRUI.Text(field.transform, "Text", "", 36, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        VRUI.Stretch(nameText.gameObject, 6);

        // Teclado QWERTY
        string[] rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        const float kw = 78f, kh = 64f, gap = 8f, top = -315f;
        for (int r = 0; r < rows.Length; r++)
        {
            string row = rows[r];
            float width = row.Length * kw + (row.Length - 1) * gap;
            float x0 = (1000f - width) / 2f;
            for (int i = 0; i < row.Length; i++)
            {
                string k = row[i].ToString();
                Button b = VRUI.Button(p, "Key " + k, k, 30, VRUI.KeyColor, () => Type(k));
                VRUI.PlaceLeft(b.gameObject, new Vector2(x0 + i * (kw + gap), top - r * (kh + gap)), new Vector2(kw, kh));
            }
        }

        float y = top - 4 * (kh + gap);
        Button space = VRUI.Button(p, "Key Space", "Espaço", 26, VRUI.KeyColor, () => Type(" "));
        VRUI.PlaceLeft(space.gameObject, new Vector2(230, y), new Vector2(330, kh));
        Button del = VRUI.Button(p, "Key Back", "Apagar", 26, VRUI.OffColor, Backspace);
        VRUI.PlaceLeft(del.gameObject, new Vector2(570, y), new Vector2(200, kh));

        Button ok = VRUI.Button(p, "Confirm", "Salvar no Hall da Fama", 32, VRUI.OnColor, Confirm);
        VRUI.PlaceBottom(ok.gameObject, new Vector2(0, 30), new Vector2(480, 80));
    }

    void BuildRankingPage()
    {
        rankingPage = VRUI.NewUI("Ranking Page", transform);
        VRUI.Stretch(rankingPage, 0);
        Transform p = rankingPage.transform;

        rankingTitle = VRUI.Text(p, "Ranking Title", "Hall da Fama", 32, FontStyles.Bold, TextAlignmentOptions.Center, VRUI.Gold);
        VRUI.PlaceTop(rankingTitle.gameObject, new Vector2(0, -170), new Vector2(900, 46));

        rankingText = VRUI.Text(p, "Ranking", "", 25, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
        rankingText.textWrappingMode = TextWrappingModes.NoWrap;
        rankingText.overflowMode = TextOverflowModes.Truncate;
        VRUI.PlaceLeft(rankingText.gameObject, new Vector2(70, -440), new Vector2(860, 480));

        Button again = VRUI.Button(p, "Play Again", "Jogar de novo", 34, VRUI.OffColor, Restart);
        VRUI.PlaceBottom(again.gameObject, new Vector2(0, 30), new Vector2(420, 80));
    }

    void Type(string s)
    {
        if (!nameStage || playerName.Length >= HallOfFame.MaxNameLength) return;
        if (s == " " && (playerName.Length == 0 || playerName.EndsWith(" "))) return;
        // Primeira letra maiúscula, demais minúsculas (fica mais legível)
        bool startOfWord = playerName.Length == 0 || playerName.EndsWith(" ");
        playerName += startOfWord ? s.ToUpperInvariant() : s.ToLowerInvariant();
        RefreshName();
    }

    void Backspace()
    {
        if (!nameStage || playerName.Length == 0) return;
        playerName = playerName.Substring(0, playerName.Length - 1);
        RefreshName();
    }

    void RefreshName()
    {
        nameText.text = (playerName.Length > 0 ? playerName : "<color=#8890a8>Jogador</color>") + "<color=#ffd24d>|</color>";
    }

    void Confirm()
    {
        if (!nameStage) return;
        nameStage = false;
        IsTyping = false;
        HallOfFame.Entry entry = HallOfFame.Add(playerName, seconds, npcs);
        rankingTitle.text = entry != null ? "Hall da Fama" : "Hall da Fama  <size=70%>(seu tempo ficou fora do top 10)</size>";
        rankingText.text = HallOfFame.BuildTable(entry);
        namePage.SetActive(false);
        rankingPage.SetActive(true);
        Debug.Log($"[Hall da Fama] {(entry != null ? entry.name : playerName)} — {VRUI.FormatTime(seconds)}, {npcs} NPCs");

        UIAlwaysOnTop onTop = GetComponent<UIAlwaysOnTop>();
        if (onTop != null) onTop.Apply();
    }

    void Restart()
    {
        // Usa o mesmo botão/GameController do Canvas do HUD (recarrega a cena)
        Button source = restartButtonSource != null ? restartButtonSource.GetComponent<Button>() : null;
        if (source != null)
        {
            source.onClick.Invoke();
            return;
        }
        GameController controller = FindAnyObjectByType<GameController>(FindObjectsInactive.Include);
        if (controller != null) controller.RestartGame();
    }

    void OnEnable()
    {
        if (Keyboard.current != null) Keyboard.current.onTextInput += OnTextInput;
    }

    void OnDisable()
    {
        if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTextInput;
        IsTyping = false;
    }

    void OnTextInput(char c)
    {
        if (!nameStage) return;
        if (char.IsLetterOrDigit(c) || c == ' ') Type(c.ToString());
        else if (c == '\b') Backspace();
    }

    void Update()
    {
        IsTyping = nameStage;
        if (Time.unscaledTime - shownAt < 1f) return;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.enterKey.wasPressedThisFrame)
        {
            if (nameStage) Confirm(); else Restart();
        }
    }
}
