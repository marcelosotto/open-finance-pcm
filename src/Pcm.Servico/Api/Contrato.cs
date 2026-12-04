using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Pcm.Servico.Api;

/// <summary>O contrato da API publicado pelo próprio módulo, com o Swagger UI em <c>/swagger</c> (ADR-008).</summary>
public static class Contrato
{
    public const string Caminho = "/swagger/validador-pcm.yaml";

    /// <summary>O YAML embutido no assembly, a partir de <c>openapi/validador-pcm.yaml</c>.</summary>
    public static string Yaml()
    {
        using var recurso = typeof(Contrato).Assembly.GetManifestResourceStream("validador-pcm.yaml")
            ?? throw new InvalidOperationException("O contrato validador-pcm.yaml não foi embutido.");
        using var leitor = new StreamReader(recurso);
        return leitor.ReadToEnd();
    }

    /// <summary>Fora do grupo autenticado: o contrato não tem dado.</summary>
    public static void Publicar(WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var yaml = Yaml();
        app.MapGet(Caminho, () => Results.Text(yaml, "application/yaml; charset=utf-8"));
        app.UseSwaggerUI(ui =>
        {
            ui.RoutePrefix = "swagger";
            ui.DocumentTitle = "API do Validador PCM";
            ui.SwaggerEndpoint(Caminho, "API do Validador PCM");
        });
    }
}
