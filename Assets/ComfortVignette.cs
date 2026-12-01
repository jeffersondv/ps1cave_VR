using UnityEngine;

/// <summary>
/// Vinheta de conforto (anti-enjoo): escurece as bordas da visão, reduzindo o campo de visão
/// percebido. Usa a malha/shader "TunnelingVignette" do XR Interaction Toolkit (cópia em
/// Resources/ComfortVignette, sem o controlador do XRI), presa à câmera.
///  - Campo de visão permanente: vinheta fixa (100% = desligada).
///  - Ao mover/girar: fecha até o "campo de visão ao mover" enquanto o jogador anda ou gira.
///  - Escurecer ao teleportar: um "piscar" curto quando o jogador salta de bloco instantaneamente
///    ou gira de uma vez (snap turn).
/// O headset define o FOV real da câmera; no VR não se altera Camera.fieldOfView.
/// Criada automaticamente pelo GameSettings ao carregar a cena.
/// </summary>
public class ComfortVignette : MonoBehaviour
{
    static ComfortVignette instance;
    static readonly int ApertureId = Shader.PropertyToID("_ApertureSize");
    static readonly int FeatherId = Shader.PropertyToID("_FeatheringEffect");

    /// <summary>Pré-visualização do menu de Configurações (null = usa GameSettings).</summary>
    public static float? PreviewPermanentFov;
    public static float? PreviewMovingFov;
    public static bool PreviewMoving;

    public float feathering = 0.18f;
    public float closeSpeed = 4f;   // abertura por segundo ao fechar
    public float openSpeed = 2f;    // ao abrir (mais lento = mais suave)
    public float moveHoldTime = 0.2f;
    public float blinkTime = 0.12f;

    Renderer rend;
    Material mat;
    Transform body;
    Vector3 lastPos;
    float lastYaw;
    float movingTimer;
    float blinkTimer;
    float current = 1f;

    /// <summary>Garante uma vinheta na câmera principal.</summary>
    public static void Ensure()
    {
        if (instance != null) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        GameObject prefab = Resources.Load<GameObject>("ComfortVignette");
        if (prefab == null)
        {
            Debug.LogWarning("[Conforto] Resources/ComfortVignette não encontrado: vinheta desativada.");
            return;
        }

        GameObject go = Instantiate(prefab, cam.transform, false);
        go.name = "Comfort Vignette";
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        instance = go.AddComponent<ComfortVignette>();
    }

    void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            mat = rend.material; // instância própria
            mat.SetFloat(FeatherId, feathering);
            mat.SetFloat(ApertureId, 1f);
            rend.enabled = false;
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (mat != null) Destroy(mat);
    }

    void LateUpdate()
    {
        if (mat == null) return;

        if (body == null)
        {
            // Segue o XR Origin (Câmera -> Camera Offset -> XR Origin), não o corpo do Player:
            // o VRTileRig gira o corpo e contra-gira o rig quando a cabeça vira, sem mudar a imagem.
            Transform cam = transform.parent;
            body = cam != null && cam.parent != null && cam.parent.parent != null ? cam.parent.parent : cam;
            if (body == null) return;
            lastPos = body.position;
            lastYaw = body.eulerAngles.y;
        }

        float dt = Time.unscaledDeltaTime;
        Vector3 pos = body.position;
        float yaw = body.eulerAngles.y;
        float moved = (pos - lastPos).magnitude;
        float turned = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
        lastPos = pos;
        lastYaw = yaw;

        // Limiar por velocidade: pequenas correções do rig (inclinar a cabeça) não contam
        float safeDt = Mathf.Max(dt, 0.001f);
        if (moved / safeDt > 0.4f || turned / safeDt > 15f) movingTimer = moveHoldTime;
        else movingTimer -= dt;

        // Salto instantâneo de bloco/andar ou giro de uma vez: "piscar"
        if (GameSettings.ComfortBlink && (moved > 0.5f || turned > 30f))
        {
            blinkTimer = blinkTime;
            current = 0f;
        }
        blinkTimer -= dt;

        float permanent = PreviewPermanentFov ?? GameSettings.ComfortPermanentFov;
        float movingFov = PreviewMovingFov ?? GameSettings.ComfortMovingFov;
        bool moving = movingTimer > 0f;

        float target = permanent;
        if ((GameSettings.ComfortVignetteOnMove && moving) || PreviewMoving) target = Mathf.Min(target, movingFov);
        if (blinkTimer > 0f) target = 0f;

        float speed = target < current ? closeSpeed : openSpeed;
        current = Mathf.MoveTowards(current, target, speed * dt);

        bool visible = current < 0.995f;
        rend.enabled = visible;
        if (visible) mat.SetFloat(ApertureId, current);
    }
}
