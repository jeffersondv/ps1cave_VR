using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Tela de Configurações, aberta pelo botão "Configurações" do menu de ajuda (mesmo Canvas World Space).
/// Montada por código na primeira vez, com o estilo do menu de ajuda. Abas:
///  - Ollama: IP e porta (teclado numérico na tela; no Editor também pelo teclado do PC) e teste de conexão.
///  - Jogador: movimento instantâneo entre blocos, giro instantâneo, velocidade e tempo até a dica.
///  - Conforto: vinheta (campo de visão) ao mover/girar, campo de visão permanente e "piscar" ao saltar.
///  - Hall da Fama: melhores tempos (nome, tempo, NPCs, data).
/// "Salvar" aplica e guarda (PlayerPrefs); "Voltar" descarta as mudanças.
/// </summary>
[RequireComponent(typeof(HelpMenu))]
public class SettingsMenu : MonoBehaviour
{
    enum Tab { Ollama, Jogador, Conforto, HallDaFama }
    enum Field { Ip, Port }

    HelpMenu help;
    GameObject panel;
    readonly Dictionary<Tab, GameObject> pages = new Dictionary<Tab, GameObject>();
    readonly Dictionary<Tab, Button> tabButtons = new Dictionary<Tab, Button>();
    Tab currentTab = Tab.Ollama;

    // Valores em edição (só valem ao Salvar)
    string ip;
    string portText;
    bool instantTile, snapTurn;
    float moveSpeed, idleSeconds;
    bool vignetteOnMove, blink;
    float movingFov, permanentFov;
    Field editing = Field.Ip;

    Image ipFieldImage, portFieldImage;
    TextMeshProUGUI ipText, portLabel, statusText, speedText, idleText, movingFovText, permanentFovText, hallText;
    Button instantButton, snapButton, vignetteButton, blinkButton, testVignetteButton, clearHallButton;
    bool testing;
    bool confirmClear;

    public bool IsOpen => panel != null && panel.activeSelf;

    void Awake()
    {
        help = GetComponent<HelpMenu>();
    }

    void Start()
    {
        if (help == null || help.content == null) return;
        SetupStyle();
        AddSettingsButtonToHelp();
    }

    void SetupStyle()
    {
        if (help.closeButton != null)
        {
            if (help.closeButton.image != null) VRUI.ButtonSprite = help.closeButton.image.sprite;
            else
            {
                var img = help.closeButton.GetComponent<Image>();
                if (img != null) VRUI.ButtonSprite = img.sprite;
            }
            var label = help.closeButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) VRUI.Font = label.font;
        }
        if (VRUI.Font == null) VRUI.Font = TMP_Settings.defaultFontAsset;
    }

    // ------------------------------------------------------------------ abrir / fechar

    public void Open() => Open(Tab.Ollama);

    void Open(Tab tab)
    {
        if (panel == null) Build();
        LoadEditingValues();
        help.content.SetActive(false);
        panel.SetActive(true);
        statusText.text = "";
        ShowTab(tab);
    }

    /// <summary>Volta para o menu de ajuda (sem salvar).</summary>
    public void Back()
    {
        Hide();
        if (help.content != null) help.content.SetActive(true);
    }

    /// <summary>Esconde a tela (usado pelo HelpMenu ao fechar/abrir).</summary>
    public void Hide()
    {
        ClearPreview();
        if (panel != null) panel.SetActive(false);
    }

    void SaveAndBack()
    {
        if (!GameSettings.IsValidIp(ip))
        {
            ShowTab(Tab.Ollama);
            statusText.text = "<color=#ff8080>IP inválido. Use o formato 192.168.0.10</color>";
            editing = Field.Ip;
            RefreshFields();
            return;
        }
        if (!int.TryParse(portText, out int port) || port <= 0 || port > 65535)
        {
            ShowTab(Tab.Ollama);
            statusText.text = "<color=#ff8080>Porta inválida (1 a 65535).</color>";
            editing = Field.Port;
            RefreshFields();
            return;
        }

        GameSettings.OllamaIp = ip;
        GameSettings.OllamaPort = port;
        GameSettings.InstantTileMovement = instantTile;
        GameSettings.SnapTurn = snapTurn;
        GameSettings.MoveSpeed = moveSpeed;
        GameSettings.IdleHintSeconds = idleSeconds;
        GameSettings.ComfortVignetteOnMove = vignetteOnMove;
        GameSettings.ComfortMovingFov = movingFov;
        GameSettings.ComfortPermanentFov = permanentFov;
        GameSettings.ComfortBlink = blink;
        GameSettings.ApplyToScene();
        GameSettings.Save();
        Debug.Log($"[Configurações] Salvas: Ollama {ip}:{port}, movimento instantâneo={instantTile}, " +
                  $"giro instantâneo={snapTurn}, velocidade={moveSpeed:0.0}, dica parado={idleSeconds:0}s, " +
                  $"vinheta ao mover={vignetteOnMove} ({movingFov:P0}), campo permanente={permanentFov:P0}, piscar={blink}");
        Back();
    }

    void LoadEditingValues()
    {
        ip = GameSettings.OllamaIp;
        portText = GameSettings.OllamaPort.ToString();
        instantTile = GameSettings.InstantTileMovement;
        snapTurn = GameSettings.SnapTurn;
        moveSpeed = GameSettings.MoveSpeed;
        idleSeconds = GameSettings.IdleHintSeconds;
        vignetteOnMove = GameSettings.ComfortVignetteOnMove;
        movingFov = GameSettings.ComfortMovingFov;
        permanentFov = GameSettings.ComfortPermanentFov;
        blink = GameSettings.ComfortBlink;
        editing = Field.Ip;
        confirmClear = false;
    }

    void ShowTab(Tab tab)
    {
        currentTab = tab;
        foreach (var kv in pages) kv.Value.SetActive(kv.Key == tab);
        foreach (var kv in tabButtons) VRUI.SetButtonColor(kv.Value, kv.Key == tab ? VRUI.Blue : VRUI.TabColor);
        if (tab != Tab.Conforto) ClearPreview();
        confirmClear = false;
        RefreshAll();
    }

    // ------------------------------------------------------------------ entrada

    void OnEnable()
    {
        if (Keyboard.current != null) Keyboard.current.onTextInput += OnTextInput;
    }

    void OnDisable()
    {
        if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTextInput;
        ClearPreview();
    }

    // Teclado do PC (Editor): dígitos, ponto e Backspace na aba Ollama
    void OnTextInput(char c)
    {
        if (!IsOpen || currentTab != Tab.Ollama) return;
        if (char.IsDigit(c) || c == '.') Type(c.ToString());
        else if (c == '\b') Backspace();
    }

    void Type(string s)
    {
        if (editing == Field.Ip)
        {
            if (s == "." && (ip.Length == 0 || ip.EndsWith(".") || ip.Split('.').Length >= 4)) return;
            if (ip.Length >= 15) return;
            ip += s;
        }
        else
        {
            if (s == "." || portText.Length >= 5) return;
            portText += s;
        }
        RefreshFields();
    }

    void Backspace()
    {
        if (editing == Field.Ip) { if (ip.Length > 0) ip = ip.Substring(0, ip.Length - 1); }
        else if (portText.Length > 0) portText = portText.Substring(0, portText.Length - 1);
        RefreshFields();
    }

    void Clear()
    {
        if (editing == Field.Ip) ip = ""; else portText = "";
        RefreshFields();
    }

    async void TestConnection()
    {
        if (testing) return;
        if (!GameSettings.IsValidIp(ip) || !int.TryParse(portText, out int port))
        {
            statusText.text = "<color=#ff8080>Preencha um IP e porta válidos.</color>";
            return;
        }

        OllamaManager ollama = FindAnyObjectByType<OllamaManager>(FindObjectsInactive.Include);
        if (ollama == null)
        {
            statusText.text = "<color=#ff8080>Nenhum OllamaManager na cena.</color>";
            return;
        }

        testing = true;
        statusText.text = $"Testando {ip}:{port}...";
        var (ok, message) = await ollama.TestConnectionAsync(ip, port);
        testing = false;
        if (statusText != null)
            statusText.text = ok ? $"<color=#80ff80>{message}</color>" : $"<color=#ff8080>{message}</color>";
    }

    void ClearHall()
    {
        if (!confirmClear)
        {
            confirmClear = true;
            VRUI.SetButtonLabel(clearHallButton, "Confirmar? Apaga tudo");
            return;
        }
        HallOfFame.Clear();
        confirmClear = false;
        RefreshAll();
    }

    // ------------------------------------------------------------------ pré-visualização do conforto

    void UpdatePreview()
    {
        if (!IsOpen || currentTab != Tab.Conforto) return;
        ComfortVignette.PreviewPermanentFov = permanentFov;
        ComfortVignette.PreviewMovingFov = movingFov;
    }

    void ClearPreview()
    {
        ComfortVignette.PreviewPermanentFov = null;
        ComfortVignette.PreviewMovingFov = null;
        ComfortVignette.PreviewMoving = false;
    }

    // ------------------------------------------------------------------ atualização visual

    void RefreshAll()
    {
        if (panel == null) return;
        RefreshFields();
        SetToggle(instantButton, instantTile);
        SetToggle(snapButton, snapTurn);
        SetToggle(vignetteButton, vignetteOnMove);
        SetToggle(blinkButton, blink);
        speedText.text = $"{moveSpeed:0.0}";
        idleText.text = $"{idleSeconds:0} s";
        movingFovText.text = $"{Mathf.RoundToInt(movingFov * 100)}%";
        permanentFovText.text = $"{Mathf.RoundToInt(permanentFov * 100)}%";
        VRUI.SetButtonLabel(testVignetteButton, ComfortVignette.PreviewMoving ? "Parar teste" : "Testar vinheta ao mover");
        hallText.text = HallOfFame.BuildTable();
        VRUI.SetButtonLabel(clearHallButton, confirmClear ? "Confirmar? Apaga tudo" : "Limpar Hall da Fama");
        UpdatePreview();
    }

    void RefreshFields()
    {
        bool ipActive = editing == Field.Ip;
        ipText.text = ip + (ipActive ? "<color=#ffd24d>|</color>" : "");
        portLabel.text = portText + (!ipActive ? "<color=#ffd24d>|</color>" : "");
        ipFieldImage.color = ipActive ? VRUI.FieldSelectedColor : VRUI.FieldColor;
        portFieldImage.color = !ipActive ? VRUI.FieldSelectedColor : VRUI.FieldColor;
    }

    static void SetToggle(Button b, bool on)
    {
        VRUI.SetButtonColor(b, on ? VRUI.OnColor : VRUI.OffColor);
        VRUI.SetButtonLabel(b, on ? "Sim" : "Não");
    }

    // ------------------------------------------------------------------ construção da UI

    void AddSettingsButtonToHelp()
    {
        if (help.closeButton == null) return;

        // Abre espaço: "Configurações" à esquerda, "Fechar e jogar" à direita
        var closeRt = (RectTransform)help.closeButton.transform;
        closeRt.anchoredPosition = new Vector2(200f, closeRt.anchoredPosition.y);

        Button settings = VRUI.Button(help.content.transform, "Settings Button", "Configurações", 34, VRUI.Blue, Open);
        Vector2 size = closeRt.sizeDelta.sqrMagnitude > 1f ? closeRt.sizeDelta : new Vector2(380f, 84f);
        VRUI.PlaceBottom(settings.gameObject, new Vector2(-200f, closeRt.anchoredPosition.y), size);
    }

    void Build()
    {
        // Painel do mesmo tamanho do menu (filho direto do Canvas, irmão do "Content")
        panel = VRUI.Frame(transform, "Settings");

        var title = VRUI.Text(panel.transform, "Title", "Configurações", 44, FontStyles.Bold,
                              TextAlignmentOptions.Center, VRUI.Gold);
        VRUI.PlaceTop(title.gameObject, new Vector2(0, -48), new Vector2(900, 64));

        // Abas
        var tabs = new[] { (Tab.Ollama, "Ollama"), (Tab.Jogador, "Jogador"), (Tab.Conforto, "Conforto"), (Tab.HallDaFama, "Hall da Fama") };
        for (int i = 0; i < tabs.Length; i++)
        {
            Tab t = tabs[i].Item1;
            Button b = VRUI.Button(panel.transform, "Tab " + tabs[i].Item2, tabs[i].Item2, 28, VRUI.TabColor, () => ShowTab(t));
            VRUI.PlaceLeft(b.gameObject, new Vector2(55 + i * 225, -115), new Vector2(215, 58));
            tabButtons[t] = b;

            var page = VRUI.NewUI("Page " + tabs[i].Item2, panel.transform);
            VRUI.Stretch(page, 0);
            pages[t] = page;
        }

        BuildOllamaPage(pages[Tab.Ollama].transform);
        BuildPlayerPage(pages[Tab.Jogador].transform);
        BuildComfortPage(pages[Tab.Conforto].transform);
        BuildHallPage(pages[Tab.HallDaFama].transform);

        // Rodapé
        Button back = VRUI.Button(panel.transform, "Back Button", "Voltar", 34, VRUI.OffColor, Back);
        VRUI.PlaceBottom(back.gameObject, new Vector2(-200, 30), new Vector2(340, 80));
        Button save = VRUI.Button(panel.transform, "Save Button", "Salvar", 34, VRUI.OnColor, SaveAndBack);
        VRUI.PlaceBottom(save.gameObject, new Vector2(200, 30), new Vector2(340, 80));

        panel.SetActive(false);
    }

    void BuildOllamaPage(Transform page)
    {
        const float lx = 60f;
        Label(page, "Servidor Ollama (mesma rede Wi-Fi)", lx, -185, 480, 30, VRUI.Gold, FontStyles.Bold);

        Label(page, "IP", lx, -245, 70, 30, Color.white, FontStyles.Bold);
        ipFieldImage = InputField(page, new Vector2(lx + 70, -245), new Vector2(390, 62), out ipText,
                                  () => { editing = Field.Ip; RefreshFields(); });

        Label(page, "Porta", lx, -320, 90, 30, Color.white, FontStyles.Bold);
        portFieldImage = InputField(page, new Vector2(lx + 90, -320), new Vector2(150, 62), out portLabel,
                                    () => { editing = Field.Port; RefreshFields(); });

        Button test = VRUI.Button(page, "Test Button", "Testar conexão", 26, VRUI.Blue, TestConnection);
        VRUI.PlaceLeft(test.gameObject, new Vector2(lx + 255, -320), new Vector2(205, 62));

        statusText = VRUI.Text(page, "Status", "", 22, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
        VRUI.PlaceLeft(statusText.gameObject, new Vector2(lx, -395), new Vector2(480, 70));

        var hint = VRUI.Text(page, "Ollama Hint",
            "No PC: deixe o Ollama aceitando conexões da rede (OLLAMA_HOST=0.0.0.0) e use o IP do PC " +
            "(ipconfig). Porta padrão: 11434.", 21, FontStyles.Italic, TextAlignmentOptions.TopLeft,
            new Color(0.8f, 0.85f, 1f));
        VRUI.PlaceLeft(hint.gameObject, new Vector2(lx, -510), new Vector2(480, 130));

        // Teclado numérico
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "0", "⌫" };
        const float kx = 610f, ky = -215f, kw = 104f, kh = 72f, gap = 12f;
        for (int i = 0; i < keys.Length; i++)
        {
            string k = keys[i];
            int col = i % 3, row = i / 3;
            UnityAction act = k == "⌫" ? (UnityAction)Backspace : () => Type(k);
            Button b = VRUI.Button(page, "Key " + k, k == "⌫" ? "Apagar" : k, k == "⌫" ? 24 : 36, VRUI.KeyColor, act);
            VRUI.PlaceLeft(b.gameObject, new Vector2(kx + col * (kw + gap), ky - row * (kh + gap)), new Vector2(kw, kh));
        }
        Button clear = VRUI.Button(page, "Key Clear", "Limpar", 28, VRUI.OffColor, Clear);
        VRUI.PlaceLeft(clear.gameObject, new Vector2(kx, ky - 4 * (kh + gap)), new Vector2(3 * kw + 2 * gap, kh));

        var keyHint = VRUI.Text(page, "Keypad Hint", "Toque no campo IP ou Porta e digite\ncom o laser + gatilho.", 20,
                                FontStyles.Italic, TextAlignmentOptions.TopLeft, new Color(0.8f, 0.85f, 1f));
        VRUI.PlaceLeft(keyHint.gameObject, new Vector2(kx, ky - 5 * (kh + gap) + 6), new Vector2(340, 60));
    }

    void BuildPlayerPage(Transform page)
    {
        instantButton = ToggleRow(page, "Movimento instantâneo entre blocos", -200,
                                  () => { instantTile = !instantTile; RefreshAll(); });
        snapButton = ToggleRow(page, "Giro instantâneo (snap turn)", -280,
                               () => { snapTurn = !snapTurn; RefreshAll(); });
        speedText = StepperRow(page, "Velocidade do movimento", -360,
                               () => { moveSpeed = Mathf.Max(1f, moveSpeed - 0.5f); RefreshAll(); },
                               () => { moveSpeed = Mathf.Min(10f, moveSpeed + 0.5f); RefreshAll(); });
        idleText = StepperRow(page, "Dica após ficar parado", -440,
                              () => { idleSeconds = Mathf.Max(3f, idleSeconds - 1f); RefreshAll(); },
                              () => { idleSeconds = Mathf.Min(60f, idleSeconds + 1f); RefreshAll(); });

        var hint = VRUI.Text(page, "Player Hint",
            "Movimento e giro instantâneos são os mais confortáveis para quem sente enjoo. " +
            "A velocidade só vale quando o movimento não é instantâneo.", 22, FontStyles.Italic,
            TextAlignmentOptions.TopLeft, new Color(0.8f, 0.85f, 1f));
        VRUI.PlaceLeft(hint.gameObject, new Vector2(60, -560), new Vector2(880, 100));
    }

    void BuildComfortPage(Transform page)
    {
        vignetteButton = ToggleRow(page, "Reduzir a visão ao mover/girar (vinheta)", -200,
                                   () => { vignetteOnMove = !vignetteOnMove; RefreshAll(); });
        movingFovText = StepperRow(page, "Campo de visão ao mover", -280,
                                   () => { movingFov = Mathf.Max(0.4f, Round5(movingFov - 0.05f)); RefreshAll(); },
                                   () => { movingFov = Mathf.Min(1f, Round5(movingFov + 0.05f)); RefreshAll(); });
        permanentFovText = StepperRow(page, "Campo de visão permanente", -360,
                                      () => { permanentFov = Mathf.Max(0.6f, Round5(permanentFov - 0.05f)); RefreshAll(); },
                                      () => { permanentFov = Mathf.Min(1f, Round5(permanentFov + 0.05f)); RefreshAll(); });
        blinkButton = ToggleRow(page, "Escurecer ao saltar de bloco ou girar", -440,
                                () => { blink = !blink; RefreshAll(); });

        testVignetteButton = VRUI.Button(page, "Test Vignette", "Testar vinheta ao mover", 26, VRUI.Blue, () =>
        {
            ComfortVignette.PreviewMoving = !ComfortVignette.PreviewMoving;
            RefreshAll();
        });
        VRUI.PlaceLeft(testVignetteButton.gameObject, new Vector2(60, -520), new Vector2(380, 60));

        var hint = VRUI.Text(page, "Comfort Hint",
            "A vinheta escurece as bordas da visão e diminui o campo de visão, reduzindo o enjoo. " +
            "Menor % = mais confortável, porém menos imersivo. O campo permanente vale o tempo todo " +
            "(100% = desligado).", 21, FontStyles.Italic, TextAlignmentOptions.TopLeft, new Color(0.8f, 0.85f, 1f));
        VRUI.PlaceLeft(hint.gameObject, new Vector2(60, -620), new Vector2(880, 110));
    }

    void BuildHallPage(Transform page)
    {
        var title = VRUI.Text(page, "Hall Title", "Melhores tempos de conclusão", 30, FontStyles.Bold,
                              TextAlignmentOptions.Center, VRUI.Gold);
        VRUI.PlaceTop(title.gameObject, new Vector2(0, -180), new Vector2(880, 44));

        hallText = VRUI.Text(page, "Hall Table", "", 25, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);
        hallText.textWrappingMode = TextWrappingModes.NoWrap;
        hallText.overflowMode = TextOverflowModes.Truncate;
        VRUI.PlaceLeft(hallText.gameObject, new Vector2(70, -440), new Vector2(860, 470));

        clearHallButton = VRUI.Button(page, "Clear Hall", "Limpar Hall da Fama", 24, VRUI.OffColor, ClearHall);
        VRUI.PlaceLeft(clearHallButton.gameObject, new Vector2(620, -705), new Vector2(320, 52));
    }

    static float Round5(float v) => Mathf.Round(v * 20f) / 20f;

    // ---- linhas

    static void Label(Transform page, string text, float x, float y, float width, float size, Color color, FontStyles style)
    {
        var t = VRUI.Text(page, "Label", text, size, style, TextAlignmentOptions.MidlineLeft, color);
        VRUI.PlaceLeft(t.gameObject, new Vector2(x, y), new Vector2(width, 62));
    }

    static Image InputField(Transform page, Vector2 pos, Vector2 size, out TextMeshProUGUI text, UnityAction onClick)
    {
        Button b = VRUI.Button(page, "Field", "", 32, VRUI.FieldColor, onClick);
        VRUI.PlaceLeft(b.gameObject, pos, size);
        text = b.GetComponentInChildren<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.MidlineLeft;
        ((RectTransform)text.transform).offsetMin = new Vector2(16, 0);
        return b.GetComponent<Image>();
    }

    const float RowLabelWidth = 420f;
    const float RowControlX = 60f + RowLabelWidth + 20f;

    static Button ToggleRow(Transform page, string label, float y, UnityAction onClick)
    {
        Label(page, label, 60, y, RowLabelWidth, 26, Color.white, FontStyles.Normal);
        Button b = VRUI.Button(page, "Toggle", "Não", 28, VRUI.OffColor, onClick);
        VRUI.PlaceLeft(b.gameObject, new Vector2(RowControlX, y), new Vector2(130, 58));
        return b;
    }

    static TextMeshProUGUI StepperRow(Transform page, string label, float y, UnityAction minus, UnityAction plus)
    {
        Label(page, label, 60, y, RowLabelWidth, 26, Color.white, FontStyles.Normal);
        Button m = VRUI.Button(page, "Minus", "-", 34, VRUI.KeyColor, minus);
        VRUI.PlaceLeft(m.gameObject, new Vector2(RowControlX, y), new Vector2(62, 58));
        var value = VRUI.Text(page, "Value", "", 27, FontStyles.Bold, TextAlignmentOptions.Center, VRUI.Gold);
        VRUI.PlaceLeft(value.gameObject, new Vector2(RowControlX + 66, y), new Vector2(150, 58));
        Button p = VRUI.Button(page, "Plus", "+", 34, VRUI.KeyColor, plus);
        VRUI.PlaceLeft(p.gameObject, new Vector2(RowControlX + 220, y), new Vector2(62, 58));
        return value;
    }
}
