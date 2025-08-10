using Microsoft.Extensions.Configuration;
using ExampleRagDotNet.Services;

class Program
{
    static async Task Main()
    {
        // Carrega configurações do appsettings.json
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        // Injeta no RagService
        var rag = new RagService(configuration);
        while(true) await rag.RunAsync();
    }
}
