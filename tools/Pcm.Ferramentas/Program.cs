using Pcm.Ferramentas;
using Pcm.Ferramentas.Comandos;

return await Roteador.Executar(args, Console.Out).ConfigureAwait(false);

namespace Pcm.Ferramentas
{
    /// <summary>Despacha os comandos dos portões (tools/portoes-no-docker.sh).</summary>
    internal static class Roteador
    {
        public const string Ajuda = """
            Uso: dotnet run --project tools/Pcm.Ferramentas -- <comando> [opções]

              cobertura conferir  --relatorios <glob> [--dominio 100] [--total 80] [--filtro-dominio "A.*;B.*"]
              anonimato varrer    [--termos <arquivo>] [--raiz .] [--arquivos a;b]
            """;

        public static async Task<int> Executar(string[] args, TextWriter saida)
        {
            var comando = string.Join(' ', args.Take(2));
            var opcoes = new Opcoes(args.Skip(2));
            try
            {
                return comando switch
                {
                    "cobertura conferir" => await ConferirCobertura.Executar(opcoes, saida).ConfigureAwait(false),
                    "anonimato varrer" => await VarrerAnonimato.Executar(opcoes, saida).ConfigureAwait(false),
                    _ => await MostrarAjuda(saida).ConfigureAwait(false),
                };
            }
            catch (Exception erro) when (erro is FileNotFoundException or DirectoryNotFoundException or InvalidDataException)
            {
                await saida.WriteLineAsync($"FALHA {erro.Message}").ConfigureAwait(false);
                return 1;
            }
        }

        private static async Task<int> MostrarAjuda(TextWriter saida)
        {
            await saida.WriteLineAsync(Ajuda).ConfigureAwait(false);
            return 2;
        }
    }
}
