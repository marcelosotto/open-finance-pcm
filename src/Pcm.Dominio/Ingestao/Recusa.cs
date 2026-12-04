namespace Pcm.Dominio.Ingestao;

/// <summary>
/// Um evento recusado: a posição no lote, a partir de 0, e o motivo, no formato que o Coletor lê (contrato de envio,
/// D19; contracts/ingestao.md da spec 001).
/// </summary>
public sealed record Recusa(int Index, string Reason);

/// <summary>Os fluxos que o ingestor aceita nesta versão.</summary>
public static class TiposDeEvento
{
    public const string ChamadaCapturada = "chamada.capturada";
}
