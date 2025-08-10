using System.Net.Http;
using System.Text;
using System.Text.Json;
using ExampleRagDotNet.Models;
using Microsoft.Extensions.Configuration;


namespace ExampleRagDotNet.Services;

public class RagService
{
    private readonly HttpClient _http;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly string _model;
    private readonly string _apiUrl;
    private readonly string[] _documents;

    public RagService(IConfiguration configuration)
    {
        _model = configuration["LlmSettings:Model"] ?? throw new ArgumentNullException("Model not configured");
        _apiUrl = configuration["LlmSettings:ApiUrl"] ?? throw new ArgumentNullException("ApiUrl not configured");

        _http = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        var dataPath = Path.Combine(AppContext.BaseDirectory, "Data", "documents.txt");
        _documents = File.Exists(dataPath) ? File.ReadAllLines(dataPath) : Array.Empty<string>();
    }

    public async Task RunAsync()
    {
        Console.WriteLine("Digite sua pergunta:");
        var question = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(question))
        {
            Console.WriteLine("Pergunta inválida.");
            return;
        }

        var relevantDocs = _documents
            .Where(doc => question.Split(" ", StringSplitOptions.RemoveEmptyEntries)
                                  .Any(word => doc.Contains(word, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (!relevantDocs.Any())
        {
            Console.WriteLine("Nenhum documento relevante encontrado.");
            return;
        }

        var context = string.Join("\n", relevantDocs.Select(d => "- " + d));

        var prompt = @$"
Você é um assistente inteligente com acesso à base de conhecimento abaixo.
Responda à pergunta usando essas informações:

Base de conhecimento:
{context}

Pergunta:
{question}
";

        var messages = new List<Message>
        {
            new() { Role = "system", Content = "Você é um assistente útil que responde com base no contexto fornecido. Não exiba raciocínio interno ou texto entre <think>. --nothink" },
            new() { Role = "user", Content = prompt }
        };

        var request = new ChatRequest
        {
            Model = _model,
            Messages = messages,
            Temperature = 0.7,
            Stream = false
        };

        // Detecta e remove a flag --think (opcional)
        bool includeThink = question.IndexOf("--think", StringComparison.OrdinalIgnoreCase) >= 0;
        if (includeThink)
        {
            question = question.Replace("--think", "", StringComparison.OrdinalIgnoreCase).Trim();
        }

        var content = new StringContent(JsonSerializer.Serialize(request, _jsonOptions), Encoding.UTF8, "application/json");

        var response = await _http.PostAsync(_apiUrl, content);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync();
        var chatResponse = JsonSerializer.Deserialize<ChatResponse>(responseBody, _jsonOptions);

        var raw = chatResponse?.Message?.Content ?? "";

        // Se não pediu --think, removemos todos os blocos <think>...</think> (processamento client-side)
        var finalOutput = includeThink ? raw : StripThinkBlocks(raw);

        Console.WriteLine("\nResposta:");
        Console.WriteLine(string.IsNullOrWhiteSpace(finalOutput) ? "(sem resposta)" : finalOutput.Trim());
    }

    /// <summary>
/// Remove todos os blocos <think ...> ... </think> (case-insensitive) sem usar regex.
/// Caso haja uma abertura sem fechamento, corta do <think até o final do texto.
/// </summary>
private static string StripThinkBlocks(string input)
{
    if (string.IsNullOrEmpty(input)) return input;

    string text = input;
    string lower = text.ToLowerInvariant();

    while (true)
    {
        int startOpen = lower.IndexOf("<think", StringComparison.Ordinal);
        if (startOpen == -1) break;

        // encontra final da tag de abertura (>)
        int openClose = lower.IndexOf('>', startOpen);
        if (openClose == -1)
        {
            // tag de abertura malformada: remove do início do <think até o fim
            text = text.Substring(0, startOpen);
            break;
        }

        // encontra tag de fechamento </think>
        int closeTag = lower.IndexOf("</think>", openClose + 1, StringComparison.Ordinal);
        if (closeTag == -1)
        {
            // sem fechamento: corta do início do <think até o fim
            text = text.Substring(0, startOpen);
            break;
        }

        // remove do <think ...> até </think>
        int removeLen = closeTag + "</think>".Length - startOpen;
        text = text.Remove(startOpen, removeLen);

        // atualiza versão lower para próxima iteração
        lower = text.ToLowerInvariant();
    }

    return text.Trim();
}
}
