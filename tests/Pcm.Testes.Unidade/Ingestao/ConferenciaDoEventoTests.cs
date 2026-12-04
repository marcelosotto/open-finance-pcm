using System.Text.Json;
using System.Text.Json.Nodes;
using Pcm.Dominio.Ingestao;

namespace Pcm.Testes.Unidade.Ingestao;

/// <summary>Cada regra da porta (research R3 da spec 001): um caso válido e o motivo de cada recusa.</summary>
public sealed class ConferenciaDoEventoTests
{
    private static string? Conferir(JsonNode evento) =>
        ConferenciaDoEvento.Conferir(JsonDocument.Parse(evento.ToJsonString()).RootElement, EventosDeTeste.Ambiente);

    private static string? ComCampo(string campo, JsonNode? valor)
    {
        var evento = EventosDeTeste.Chamada();
        evento[campo] = valor;
        return Conferir(evento);
    }

    private static string? SemCampo(string campo)
    {
        var evento = EventosDeTeste.Chamada();
        evento.Remove(campo);
        return Conferir(evento);
    }

    [Fact]
    public void Evento_valido_entra() => Assert.Null(Conferir(EventosDeTeste.Chamada()));

    [Fact]
    public void Evento_do_Coletor_com_campos_vazios_e_opcionais_ausentes_entra()
    {
        var evento = EventosDeTeste.Chamada();
        evento["endpoint"] = "";
        evento["apiVersion"] = "";
        evento["family"] = "";
        evento["frequencyClass"] = "";
        evento["unknownEndpoint"] = true;
        evento.Remove("clientSSId");
        evento.Remove("correlationId");
        evento["timeToFirstByte"] = null;
        Assert.Null(Conferir(evento));
    }

    [Fact]
    public void Falha_de_conexao_sem_status_entra() => Assert.Null(Conferir(EventosDeTeste.Chamada(status: null)));

    [Fact]
    public void Server_sem_prefixo_e_sem_additionalInfo_entra()
    {
        var evento = EventosDeTeste.Chamada();
        evento["role"] = "SERVER";
        evento.Remove("endpointUriPrefix");
        evento.Remove("additionalInfo");
        Assert.Null(Conferir(evento));
    }

    [Fact]
    public void Hashes_com_versao_entram()
    {
        var evento = EventosDeTeste.Chamada();
        evento["documentHash"] = new string('a', 64);
        evento["accountHash"] = new string('B', 64);
        evento["hmacKeyVersion"] = "v1";
        Assert.Null(Conferir(evento));
    }

    [Fact]
    public void Nao_objeto_e_recusado() => Assert.Equal("o evento não é um objeto JSON", Conferir(JsonValue.Create(3)));

    [Theory]
    [InlineData("consentId")]
    [InlineData("errorCodes")]
    [InlineData("personType")]
    public void Propriedade_de_additionalInfo_no_primeiro_nivel_e_recusada(string campo) =>
        Assert.Equal($"{campo} vai dentro de additionalInfo", ComCampo(campo, "x"));

    [Theory]
    [InlineData("responseBody")]
    [InlineData("authorization")]
    [InlineData("queryString")]
    public void Campo_fora_do_contrato_e_recusado(string campo) =>
        Assert.Equal($"campo fora do contrato: {campo}", ComCampo(campo, "x"));

    [Theory]
    [InlineData("eventType", "resposta.capturada", "eventType deve ser chamada.capturada")]
    [InlineData("schemaVersion", "cinco", "schemaVersion ausente ou fora do formato SemVer")]
    [InlineData("schemaVersion", "1.0.0", "schemaVersion 1.0.0 incompatível: o ingestor aceita a versão 0.x")]
    [InlineData("source", "outro", "source deve ser trafego, coleta ou carga")]
    [InlineData("environment", "producao", "environment diferente do ambiente do ingestor (local)")]
    [InlineData("producedAt", "ontem", "producedAt ausente ou inválido")]
    [InlineData("producer", "", "producer ausente")]
    [InlineData("eventId", "123", "eventId ausente ou não é UUID")]
    [InlineData("receivedFapiInteractionId", "abc", "receivedFapiInteractionId deve ser UUID ou vazio")]
    [InlineData("role", "OUTRO", "role deve ser CLIENT ou SERVER")]
    [InlineData("timestamp", "x", "timestamp ausente ou inválido")]
    [InlineData("httpMethod", "", "httpMethod ausente")]
    [InlineData("path", "", "path ausente")]
    [InlineData("path", "/a?cpf=1", "path não pode trazer query string")]
    [InlineData("endpointUriPrefix", "", "endpointUriPrefix é obrigatório no CLIENT")]
    [InlineData("outcome", "outro", "outcome deve ser response, timeout, connection-failure ou cancelled-before-send")]
    [InlineData("statusOrigin", "outro", "statusOrigin deve ser counterparty ou intermediary")]
    [InlineData("documentHash", "abc", "documentHash deve ter 64 caracteres hexadecimais")]
    public void Texto_invalido_e_recusado(string campo, string valor, string motivo) => Assert.Equal(motivo, ComCampo(campo, valor));

    [Theory]
    [InlineData("attempt", 0, "attempt deve ser 1 ou mais")]
    [InlineData("processTimespan", 0, "processTimespan deve ser maior que zero")]
    [InlineData("timeToFirstByte", -1, "timeToFirstByte deve ser zero ou mais, ou vazio")]
    [InlineData("responseBytes", -1, "responseBytes deve ser zero ou mais")]
    [InlineData("statusCode", 100, "statusCode deve ficar entre 200 e 599")]
    public void Numero_invalido_e_recusado(string campo, int valor, string motivo) => Assert.Equal(motivo, ComCampo(campo, valor));

    [Fact]
    public void Status_zero_explica_o_408() =>
        Assert.Equal("statusCode 0 não existe: o timeout de 15 segundos é 408, e a falha sem status deixa statusCode vazio", ComCampo("statusCode", 0));

    [Fact]
    public void Status_vazio_com_resposta_e_recusado() =>
        Assert.StartsWith("statusCode vazio só vale com outcome connection-failure", ComCampo("statusCode", null));

    [Theory]
    [InlineData("endpoint")]
    [InlineData("clientSSId")]
    public void Campo_de_texto_com_outro_tipo_e_recusado(string campo) => Assert.NotNull(ComCampo(campo, 5));

    [Fact]
    public void UnknownEndpoint_sem_booleano_e_recusado() => Assert.Equal("unknownEndpoint deve ser verdadeiro ou falso", ComCampo("unknownEndpoint", "sim"));

    [Fact]
    public void AdditionalInfo_que_nao_e_objeto_e_recusado() => Assert.Equal("additionalInfo deve ser um objeto", ComCampo("additionalInfo", "x"));

    [Fact]
    public void Client_sem_additionalInfo_e_recusado() => Assert.StartsWith("additionalInfo é obrigatório no CLIENT", SemCampo("additionalInfo"));

    [Fact]
    public void Hash_de_outro_tipo_e_recusado() => Assert.Equal("accountHash deve ser texto ou vazio", ComCampo("accountHash", 1));

    [Fact]
    public void Hash_sem_versao_e_recusado() =>
        Assert.Equal("hmacKeyVersion é obrigatório com documentHash ou accountHash", ComCampo("documentHash", new string('0', 64)));

    [Theory]
    [InlineData("path", "/open-banking/x/123.456.789-09")]
    [InlineData("correlationId", "52998224725")]
    public void Documento_em_claro_e_recusado(string campo, string valor) =>
        Assert.Equal($"documento de cliente em claro em {campo}: envie só o pseudônimo", ComCampo(campo, valor));

    [Fact]
    public void Documento_dentro_de_additionalInfo_e_recusado()
    {
        var evento = EventosDeTeste.Chamada();
        evento["additionalInfo"] = new JsonObject { ["lista"] = new JsonArray("11.222.333/0001-81") };
        Assert.Equal("documento de cliente em claro em additionalInfo: envie só o pseudônimo", Conferir(evento));
    }

    [Fact]
    public void Identificadores_nao_passam_pelo_detector()
    {
        var evento = EventosDeTeste.Chamada();
        evento["additionalInfo"] = new JsonObject { ["consentId"] = "urn:bancoalfa:C1DD33123", ["numero"] = 52998224725 };
        Assert.Null(Conferir(evento));
    }

    [Theory]
    [InlineData("schemaVersion", "schemaVersion ausente ou fora do formato SemVer")]
    [InlineData("producer", "producer ausente")]
    [InlineData("attempt", "attempt deve ser 1 ou mais")]
    [InlineData("timestamp", "timestamp ausente ou inválido")]
    [InlineData("processTimespan", "processTimespan deve ser maior que zero")]
    [InlineData("httpMethod", "httpMethod ausente")]
    [InlineData("path", "path ausente")]
    [InlineData("endpointUriPrefix", "endpointUriPrefix é obrigatório no CLIENT")]
    [InlineData("unknownEndpoint", "unknownEndpoint deve ser verdadeiro ou falso")]
    [InlineData("responseBytes", "responseBytes deve ser zero ou mais")]
    [InlineData("eventType", "eventType deve ser chamada.capturada")]
    public void Campo_obrigatorio_ausente_e_recusado(string campo, string motivo) => Assert.Equal(motivo, SemCampo(campo));

    [Fact]
    public void TimeToFirstByte_ausente_entra() => Assert.Null(SemCampo("timeToFirstByte"));

    [Fact]
    public void Tipo_errado_e_recusado()
    {
        Assert.Equal("eventType deve ser chamada.capturada", ComCampo("eventType", 1));
        Assert.Equal("timeToFirstByte deve ser zero ou mais, ou vazio", ComCampo("timeToFirstByte", "x"));
    }

    [Fact]
    public void Numero_que_nao_e_inteiro_e_recusado() => Assert.Equal("attempt deve ser 1 ou mais", ComCampo("attempt", 1.5));
}
