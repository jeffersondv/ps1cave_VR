using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class DungeonNPC : MonoBehaviour
{
    [SerializeField] private OllamaManager ollamaManager;

    [Tooltip("Quem é o NPC e o que ele sabe. Seja curto: 1 a 3 frases. O estado do jogo é adicionado automaticamente.")]
    [TextArea(3, 5)]
    [SerializeField] private string systemPrompt =
        "Você é um velho mago preso na masmorra de Phantasy Star. " +
        "Responda em no máximo 2 frases, de forma mística e retro." +
		"Você sabe que essa caverna é Naula e tem uma padaria.";

    [Tooltip("Frase que o jogador \"diz\" ao NPC ao interagir.")]
    [SerializeField] private string playerGreeting = "Olá, qual o nome desse lugar ?";

    [Tooltip("Título da caixa de diálogo quando o NPC não tem nome definido.")]
    [SerializeField] private string defaultTitle = "???";

    [Header("Conversa ao interagir")]
    [Tooltip("Se marcado, o Ollama (ou a lista de frases) responde já na primeira interação, " +
             "usando a fala do jogador acima. A \"Ajuda especial\" continua aparecendo normalmente.")]
    [SerializeField] private bool falarAoInteragir = false;
    public bool FalarAoInteragir => falarAoInteragir;

    [Header("Ajuda especial (Ollama)")]
    [Tooltip("Quantas interações até aparecer a opção \"Ajuda especial\".")]
    [Min(1)] public int interactionsForSpecialHelp = 3;

    [Tooltip("Pergunta enviada ao Ollama quando o jogador escolhe \"Ajuda especial\".")]
    [TextArea(2, 4)]
    [SerializeField] private string specialHelpRequest =
        "Estou perdido. Preciso de uma ajuda especial: o que devo fazer agora para avançar?";

    [Tooltip("Mensagem mostrada enquanto o Ollama gera a resposta.")]
    [SerializeField] private string thinkingMessage = "Hmm... deixe-me pensar...";

    public enum FonteDaResposta
    {
        DicaDoJogo,      // comportamento original: dica da etapa atual (GameHintContext)
        FrasesFixas,     // mostra uma das frases abaixo exatamente como escrita (sem Ollama)
        FrasesVariadas   // escolhe uma das frases abaixo e o Ollama a reescreve com a voz do NPC
    }

    public enum OrdemDasFrases { Aleatoria, EmSequencia }

    [Header("Frases do NPC")]
    [Tooltip("DicaDoJogo: usa a dica da etapa do jogo.\n" +
             "FrasesFixas: mostra uma das frases da lista, sem chamar o Ollama.\n" +
             "FrasesVariadas: escolhe uma frase da lista e o Ollama a diz com outras palavras.")]
    [SerializeField] private FonteDaResposta fonteDaResposta = FonteDaResposta.DicaDoJogo;
    [Tooltip("Aleatoria: sorteia (sem repetir a anterior). EmSequencia: segue a ordem da lista e recomeça no fim.")]
    [SerializeField] private OrdemDasFrases ordemDasFrases = OrdemDasFrases.Aleatoria;
    [TextArea(2, 4)]
    [SerializeField] private List<string> frases = new List<string>();

    [Header("Prompt dinâmico")]
    [Tooltip("ReescreverDica: o jogo escolhe a dica da etapa atual e o Ollama só a diz com a voz do NPC (mais confiável).\n" +
             "GerarComContexto: o Ollama cria a resposta com os fatos do andar e o estado do jogador.")]
    [SerializeField] private IdleHelpTextOllama.OllamaHintMode modo = IdleHelpTextOllama.OllamaHintMode.ReescreverDica;
    [Tooltip("Envia ao Ollama os fatos do andar atual, o inventário e os arredores do jogador.")]
    [SerializeField] private bool usarEstadoDoJogo = true;
    [Tooltip("Limite de palavras pedido ao modelo.")]
    [Min(8)] [SerializeField] private int maxPalavras = 25;
    [Tooltip("A resposta é cortada (em fim de frase) se passar disto.")]
    [Min(40)] [SerializeField] private int maxCaracteres = 160;
    [Tooltip("A persona é reduzida a este tamanho (personas longas confundem modelos pequenos).")]
    [Min(0)] [SerializeField] private int maxPersonaChars = 200;
    [Tooltip("Mostra no Console o prompt enviado e a resposta.")]
    [SerializeField] private bool logPrompts = false;

    public string SystemPrompt => systemPrompt;
    public string PlayerGreeting => playerGreeting;
    public int InteractionCount => interactionCount;
    public bool IsThinking => isThinking;

    private bool isThinking = false;
    private int interactionCount = 0;
    private int specialHelpCount = 0;                       // quantas ajudas especiais já deu nesta etapa
    private string specialHelpStageId;
    private readonly List<string> previousAnswers = new List<string>();
    private int lastPhraseIndex = -1;

    private bool UsaFrases => fonteDaResposta != FonteDaResposta.DicaDoJogo && PhraseCount() > 0;

    /// <summary>
    /// Conta uma conversa com o NPC. Retorna true quando a opção "Ajuda especial" deve aparecer.
    /// </summary>
    public bool RegisterInteraction()
    {
        interactionCount++;
        return interactionCount >= interactionsForSpecialHelp;
    }

    /// <summary>Chamado ao selecionar "Ajuda especial": pede a resposta ao Ollama.</summary>
    public void RequestSpecialHelp(string title)
    {
        Ask(specialHelpRequest, title);
    }

    /// <summary>Conversa normal (interação com o NPC): envia a fala do jogador ao Ollama.</summary>
    public void Converse(string title)
    {
        Ask(playerGreeting, title);
    }

    private void Ask(string playerInput, string title)
    {
        if (isThinking)
            return;

        // Frase fixa: resposta imediata, sem mensagem de "pensando"
        bool respostaImediata = UsaFrases && fonteDaResposta == FonteDaResposta.FrasesFixas;
        if (!respostaImediata && DialogueManager.Instance != null && !string.IsNullOrWhiteSpace(thinkingMessage))
        {
            string dialogTitle = string.IsNullOrWhiteSpace(title) ? defaultTitle : title;
            DialogueManager.Instance.ShowMessage(dialogTitle, thinkingMessage);
        }

        TalkToNPC(playerInput, title);
    }

    private void Awake()
    {
        if (ollamaManager == null)
            ollamaManager = GetComponent<OllamaManager>();
    }

    public async void TalkToNPC(string playerInput, string title = null)
    {
        if (UsaFrases)
        {
            await SayPhrase(title);
            return;
        }

        if (ollamaManager == null)
        {
            Debug.LogError($"[DungeonNPC] '{name}' sem OllamaManager.", this);
            return;
        }

        // Evita várias requisições simultâneas se o jogador apertar o botão repetidamente
        if (isThinking)
            return;

        isThinking = true;
        Debug.Log($"[DungeonNPC] '{name}' pensando na resposta...", this);

        PlayerController player = GameHintContext.FindPlayer();

        // Pegou a chave/cristal ou mudou de andar: as dicas recomeçam para a nova etapa
        string stageId = GameHintContext.CurrentStageId(player);
        if (stageId != specialHelpStageId)
        {
            specialHelpStageId = stageId;
            specialHelpCount = 0;
            previousAnswers.Clear();
        }

        // A ajuda especial começa já concreta (o jogador conversou várias vezes) e fica mais direta a cada pedido
        int hintNumber = 1 + specialHelpCount;
        string fixedHint = GameHintContext.SelectHint(GameHintContext.CurrentLevel(player), player, hintNumber, out string objective);

        string system, user;
        if (modo == IdleHelpTextOllama.OllamaHintMode.ReescreverDica && !string.IsNullOrWhiteSpace(fixedHint))
        {
            system = GameHintContext.RewriteSystemPrompt(systemPrompt, maxPersonaChars, maxPalavras);
            user = "Dica: " + fixedHint;
        }
        else
        {
            system = BuildSystemPrompt(player, objective, hintNumber);
            user = BuildUserMessage(player, playerInput);
        }
        if (logPrompts)
            Debug.Log($"[DungeonNPC] '{name}' SYSTEM:\n{system}\n\nUSER:\n{user}", this);

        string npcResponse;
        try
        {
            npcResponse = await ollamaManager.SendPromptAsync(system, user);
        }
        finally
        {
            isThinking = false;
        }

        npcResponse = GameHintContext.CleanResponse(npcResponse, 2, maxCaracteres);
        if (logPrompts)
            Debug.Log($"[DungeonNPC] '{name}' RESPOSTA: {npcResponse}", this);

        // Ollama fora do ar ou resposta inválida: a dica fixa da etapa garante uma ajuda útil
        if (string.IsNullOrEmpty(npcResponse))
            npcResponse = fixedHint;
        if (string.IsNullOrEmpty(npcResponse))
            return;

        specialHelpCount++;
        previousAnswers.Add(npcResponse);
        if (previousAnswers.Count > 3) previousAnswers.RemoveAt(0);

        Debug.Log($"NPC: {npcResponse}");

        if (DialogueManager.Instance != null)
        {
            string dialogTitle = string.IsNullOrWhiteSpace(title) ? defaultTitle : title;
            DialogueManager.Instance.ShowMessage(dialogTitle, npcResponse);
        }
    }

    // ------------------------------------------------------------------ frases

    private int PhraseCount()
    {
        if (frases == null) return 0;
        int n = 0;
        foreach (string f in frases)
            if (!string.IsNullOrWhiteSpace(f)) n++;
        return n;
    }

    private string PickPhrase()
    {
        var validas = new List<int>();
        for (int i = 0; i < frases.Count; i++)
            if (!string.IsNullOrWhiteSpace(frases[i])) validas.Add(i);
        if (validas.Count == 0) return null;

        int escolhido;
        if (ordemDasFrases == OrdemDasFrases.EmSequencia)
        {
            // Próxima frase válida depois da última dita (volta ao início no fim da lista)
            escolhido = validas[0];
            foreach (int i in validas)
                if (i > lastPhraseIndex) { escolhido = i; break; }
        }
        else
        {
            // Sorteio sem repetir a frase anterior (quando há mais de uma)
            if (validas.Count > 1) validas.Remove(lastPhraseIndex);
            escolhido = validas[Random.Range(0, validas.Count)];
        }

        lastPhraseIndex = escolhido;
        return frases[escolhido].Trim();
    }

    private async System.Threading.Tasks.Task SayPhrase(string title)
    {
        if (isThinking)
            return;

        string frase = PickPhrase();
        if (string.IsNullOrEmpty(frase))
            return;

        string resposta = frase;
        if (fonteDaResposta == FonteDaResposta.FrasesVariadas && ollamaManager != null)
        {
            string persona = GameHintContext.ShortPersona(systemPrompt, maxPersonaChars);
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(persona)) sb.AppendLine(persona);
            sb.AppendLine("Tarefa: dizer a frase recebida ao jogador com outras palavras, como fala sua.");
            sb.Append("Regras: português do Brasil; 1 ou 2 frases; no máximo ").Append(maxPalavras)
              .Append(" palavras; mantenha exatamente o sentido e todos os nomes da frase; não acrescente informações; ")
              .AppendLine("sem saudação, aspas, listas ou markdown.");
            string system = sb.ToString();
            string user = "Frase: " + frase;

            if (logPrompts)
                Debug.Log($"[DungeonNPC] '{name}' SYSTEM:\n{system}\n\nUSER:\n{user}", this);

            isThinking = true;
            string gerada;
            try
            {
                gerada = await ollamaManager.SendPromptAsync(system, user);
            }
            finally
            {
                isThinking = false;
            }

            gerada = GameHintContext.CleanResponse(gerada, 2, maxCaracteres);
            if (logPrompts)
                Debug.Log($"[DungeonNPC] '{name}' RESPOSTA: {gerada}", this);

            // Ollama fora do ar ou resposta inválida: usa a frase original
            if (!string.IsNullOrEmpty(gerada))
                resposta = gerada;
        }

        Debug.Log($"NPC: {resposta}");
        if (DialogueManager.Instance != null)
        {
            string dialogTitle = string.IsNullOrWhiteSpace(title) ? defaultTitle : title;
            DialogueManager.Instance.ShowMessage(dialogTitle, resposta);
        }
    }

    // ------------------------------------------------------------------ prompt

    // Modo GerarComContexto
    private string BuildSystemPrompt(PlayerController player, string objective, int hintNumber)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Você é um personagem de um jogo de exploração de masmorra e responde ao jogador.");
        string persona = GameHintContext.ShortPersona(systemPrompt, maxPersonaChars);
        if (!string.IsNullOrWhiteSpace(persona))
            sb.AppendLine("QUEM VOCÊ É E O QUE SABE (se contradizer os FATOS DO JOGO, valem os fatos): " + persona);
        sb.AppendLine();

        if (usarEstadoDoJogo)
        {
            string facts = GameHintContext.LevelFacts(GameHintContext.CurrentLevel(player), objective);
            if (!string.IsNullOrEmpty(facts))
            {
                sb.Append(facts);
                sb.AppendLine();
            }
        }

        sb.Append(GameHintContext.ResponseRules(maxPalavras));
        sb.AppendLine(GameHintContext.DetailInstruction(hintNumber));
        return sb.ToString();
    }

    private string BuildUserMessage(PlayerController player, string playerInput)
    {
        var sb = new StringBuilder();
        sb.AppendLine("O jogador pergunta: " + (string.IsNullOrWhiteSpace(playerInput) ? playerGreeting : playerInput.Trim()));

        if (usarEstadoDoJogo)
        {
            sb.AppendLine();
            sb.Append(GameHintContext.PlayerState(player));
        }

        if (previousAnswers.Count > 0)
        {
            sb.AppendLine("- Você já disse (não repita, avance a dica):");
            foreach (string a in previousAnswers) sb.AppendLine("  * " + a);
        }
        return sb.ToString();
    }
}
