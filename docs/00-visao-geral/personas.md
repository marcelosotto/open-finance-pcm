# Personas

Usadas em: [cenários Gherkin](../01-requisitos/gherkin/) · [casos de uso](../01-requisitos/casos-de-uso/README.md)

Servem para simular os casos de uso e escrever os cenários. Todos os nomes são fictícios.

## Quem usa o Validador PCM

### Helena — analista de conformidade Open Finance
Responde pelos reportes da instituição. Quer saber, antes do fechamento oficial, quais eventos vão faltar, quais vão chegar fora do prazo e com quais participantes vai haver divergência. Trata as ocorrências e registra a decisão.

### Igor — engenheiro de Open Finance
É o ponto de contato técnico com o fornecedor de Open Finance, que envia os reportes à PCM oficial. Quer ver o item que o Validador PCM apontou, a regra, o campo e a evidência, para acionar o fornecedor antes do próximo lote ou do fim do prazo.

### Júlia — SRE
Recebe os alertas de indicador: disponibilidade caindo, p95 acima da meta, taxa de erro subindo. Quer saber qual endpoint e qual contraparte puxam o número.

### Lucas — gerente de produto Open Finance
Acompanha a tendência dos indicadores e as divergências recorrentes com cada participante, para levar ao fórum do ecossistema.

## Instituições de exemplo

| Instituição | Papel nos exemplos |
|---|---|
| **Instituição A** | A dona da plataforma. Receptora quando os sistemas dela chamam; transmissora quando as APIs dela recebem chamadas. Reporta à PCM oficial por meio do fornecedor de Open Finance |
| **Banco Alfa** | Transmissora estável, com quem quase tudo bate |
| **Banco Beta** | Transmissora lenta: nossas chamadas a ela terminam em timeout, e ela tende a reportar 200 |
| **Instituição Gama** | Receptora que chama a Instituição A como transmissora |
| **Cooperativa Delta** | Transmissora com relógio adiantado, que gera divergência de horário |

Os identificadores de organização nos exemplos são UUIDs fictícios, como `aaaaaaaa-0000-4000-8000-00000000000a` para a Instituição A.

## Eventos de exemplo

| Evento | Situação |
|---|---|
| Chamada da Instituição A ao `GET /accounts/v2/accounts` do Banco Alfa, 200 em 320 ms | Medido, reportado e coerente |
| Chamada ao Banco Beta que estourou o timeout da Instituição A | Medido sem resposta; o Banco Beta provavelmente reporta 200 com tempo longo |
| Chamada da Instituição Gama à Instituição A, 500 | Medido como SERVER; deve aparecer no lote como SERVER |
| Chamada medida que não está em nenhum lote | Evento faltando no reporte |
