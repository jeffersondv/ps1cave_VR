using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configurações do jogo editáveis pelo menu (Configurações), salvas em PlayerPrefs.
/// Se nada foi salvo ainda, os valores padrão vêm do que está configurado na cena (Inspector).
/// São reaplicadas a cada cena carregada (inclusive ao reiniciar), antes dos Start().
/// </summary>
public static class GameSettings
{
    const string Prefix = "ps1cave.settings.";
    const string KeySaved = Prefix + "saved";

    public static string OllamaIp = "192.168.1.100";
    public static int OllamaPort = 11434;
    public static bool InstantTileMovement;
    public static bool SnapTurn = true;
    public static float MoveSpeed = 3f;
    public static float IdleHintSeconds = 5f;

    // Conforto (anti-enjoo) — ver ComfortVignette. Campo de visão: 1 = 100% (sem vinheta)
    public static bool ComfortVignetteOnMove = true;
    public static float ComfortMovingFov = 0.7f;
    public static float ComfortPermanentFov = 1f;
    public static bool ComfortBlink = false;

    public static bool HasSaved => PlayerPrefs.GetInt(KeySaved, 0) == 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Chamado depois dos Awake() e antes dos Start() da cena: o Ollama já aquece no IP certo
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ComfortVignette.Ensure();

        if (HasSaved)
        {
            Load();
            ApplyToScene();
        }
        else
        {
            CaptureFromScene();
        }
    }

    /// <summary>Lê os valores atuais dos componentes da cena (padrões do Inspector).</summary>
    public static void CaptureFromScene()
    {
        OllamaManager ollama = Object.FindAnyObjectByType<OllamaManager>();
        if (ollama != null)
        {
            OllamaIp = ollama.ServerIp;
            OllamaPort = ollama.Port;
        }

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            InstantTileMovement = player.instantTileMovement;
            SnapTurn = player.snapTurnInstantaneoVR;
            MoveSpeed = player.moveSpeed;
        }

        IdleHelpTextOllama idle = Object.FindAnyObjectByType<IdleHelpTextOllama>();
        if (idle != null)
            IdleHintSeconds = idle.idleTimeLimit;
    }

    public static void Load()
    {
        OllamaIp = PlayerPrefs.GetString(Prefix + "ollamaIp", OllamaIp);
        OllamaPort = PlayerPrefs.GetInt(Prefix + "ollamaPort", OllamaPort);
        InstantTileMovement = PlayerPrefs.GetInt(Prefix + "instantTile", InstantTileMovement ? 1 : 0) == 1;
        SnapTurn = PlayerPrefs.GetInt(Prefix + "snapTurn", SnapTurn ? 1 : 0) == 1;
        MoveSpeed = PlayerPrefs.GetFloat(Prefix + "moveSpeed", MoveSpeed);
        IdleHintSeconds = PlayerPrefs.GetFloat(Prefix + "idleHint", IdleHintSeconds);
        ComfortVignetteOnMove = PlayerPrefs.GetInt(Prefix + "vignetteOnMove", ComfortVignetteOnMove ? 1 : 0) == 1;
        ComfortMovingFov = PlayerPrefs.GetFloat(Prefix + "movingFov", ComfortMovingFov);
        ComfortPermanentFov = PlayerPrefs.GetFloat(Prefix + "permanentFov", ComfortPermanentFov);
        ComfortBlink = PlayerPrefs.GetInt(Prefix + "blink", ComfortBlink ? 1 : 0) == 1;
    }

    public static void Save()
    {
        PlayerPrefs.SetString(Prefix + "ollamaIp", OllamaIp);
        PlayerPrefs.SetInt(Prefix + "ollamaPort", OllamaPort);
        PlayerPrefs.SetInt(Prefix + "instantTile", InstantTileMovement ? 1 : 0);
        PlayerPrefs.SetInt(Prefix + "snapTurn", SnapTurn ? 1 : 0);
        PlayerPrefs.SetFloat(Prefix + "moveSpeed", MoveSpeed);
        PlayerPrefs.SetFloat(Prefix + "idleHint", IdleHintSeconds);
        PlayerPrefs.SetInt(Prefix + "vignetteOnMove", ComfortVignetteOnMove ? 1 : 0);
        PlayerPrefs.SetFloat(Prefix + "movingFov", ComfortMovingFov);
        PlayerPrefs.SetFloat(Prefix + "permanentFov", ComfortPermanentFov);
        PlayerPrefs.SetInt(Prefix + "blink", ComfortBlink ? 1 : 0);
        PlayerPrefs.SetInt(KeySaved, 1);
        PlayerPrefs.Save();
    }

    /// <summary>Apaga o que foi salvo; na próxima cena valem os valores do Inspector.</summary>
    public static void ResetSaved()
    {
        foreach (string k in new[] { "ollamaIp", "ollamaPort", "instantTile", "snapTurn", "moveSpeed", "idleHint",
                                   "vignetteOnMove", "movingFov", "permanentFov", "blink" })
            PlayerPrefs.DeleteKey(Prefix + k);
        PlayerPrefs.DeleteKey(KeySaved);
        PlayerPrefs.Save();
    }

    /// <summary>Aplica os valores atuais em todos os componentes da cena.</summary>
    public static void ApplyToScene()
    {
        foreach (OllamaManager ollama in Object.FindObjectsByType<OllamaManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ollama.SetServer(OllamaIp, OllamaPort);

        foreach (PlayerController player in Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            player.instantTileMovement = InstantTileMovement;
            player.snapTurnInstantaneoVR = SnapTurn;
            player.moveSpeed = MoveSpeed;
        }

        foreach (IdleHelpTextOllama idle in Object.FindObjectsByType<IdleHelpTextOllama>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            idle.idleTimeLimit = IdleHintSeconds;
    }

    /// <summary>IPv4 válido (4 números de 0 a 255).</summary>
    public static bool IsValidIp(string ip)
    {
        if (string.IsNullOrEmpty(ip)) return false;
        string[] parts = ip.Split('.');
        if (parts.Length != 4) return false;
        foreach (string p in parts)
            if (p.Length == 0 || p.Length > 3 || !int.TryParse(p, out int n) || n < 0 || n > 255) return false;
        return true;
    }
}
