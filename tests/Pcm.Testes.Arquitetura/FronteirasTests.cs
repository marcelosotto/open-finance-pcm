using NetArchTest.Rules;

namespace Pcm.Testes.Arquitetura;

/// <summary>O domínio é puro (constituição VIII, ADR-006): não conhece o serviço nem a infraestrutura.</summary>
public sealed class FronteirasTests
{
    [Fact]
    public void Dominio_nao_depende_do_servico_nem_da_infraestrutura()
    {
        var resultado = Types.InAssembly(typeof(Pcm.Dominio.Ingestao.ConferenciaDoEvento).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Pcm.Servico", "Pcm.Host", "Microsoft.AspNetCore", "Confluent.Kafka", "MongoDB")
            .GetResult();
        Assert.True(resultado.IsSuccessful, string.Join(", ", resultado.FailingTypeNames ?? []));
    }

    [Fact]
    public void Servico_nao_depende_do_host()
    {
        var resultado = Types.InAssembly(typeof(Pcm.Servico.Composicao).Assembly)
            .ShouldNot()
            .HaveDependencyOn("Pcm.Host")
            .GetResult();
        Assert.True(resultado.IsSuccessful, string.Join(", ", resultado.FailingTypeNames ?? []));
    }
}
