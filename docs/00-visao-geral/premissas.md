# Premissas do Projeto

Premissas valem para **toda** a documentação e para todo o desenvolvimento. Qualquer exceção precisa estar escrita e justificada.

**Situação:** rascunho, aguardando revisão ([PA16](../07-gerenciamento/perguntas.md#pa16)).

## <a id="pr01"></a>PR01 — O padrão é a regra oficial do Open Finance
Nomes de campos, códigos, status, eventos, prazos, validações e fórmulas de indicador seguem a documentação pública e vigente do Open Finance Brasil e do Banco Central, nunca a POC nem suposição. Toda regra derivada dela cita a fonte, com link e versão, em [referências](referencias.md). Se a regra oficial existe, ela vale; afastar-se dela só com um ADR que diga o motivo. Uma meta interna pode ser **mais rígida** que a oficial, para avisar antes, mas nunca mais frouxa. A [ordem das fontes](referencias.md#ordem-das-fontes) resolve conflitos.

## <a id="pr02"></a>PR02 — O PCM antecipa; não substitui
O resultado do PCM é uma **previsão** do que a PCM oficial vai apontar. Ele não muda o reporte oficial nem o número oficial. Quando a PCM oficial e o PCM discordarem, vale a oficial, e a diferença vira defeito do PCM a investigar.

## <a id="pr03"></a>PR03 — O PCM não envia nada à PCM oficial
O PCM só lê e valida. Ele nunca envia, corrige nem retifica um reporte. Quem envia é o sistema de reporte, que continua sendo o caminho oficial ([PA04](../07-gerenciamento/perguntas.md#pa04)). Assim, um defeito no PCM não afeta a conformidade.

## <a id="pr04"></a>PR04 — O PCM nunca atrasa nem derruba quem produz
Coletor, transmissora e sistema de reporte entregam eventos ao PCM sem esperar validação. Se o PCM estiver fora, os produtores seguem; o PCM recupera o atraso quando voltar ([ADR-002](../05-adr/ADR-002-ingestao-por-endpoint-e-log-duravel.md)).

## <a id="pr05"></a>PR05 — Sem dado pessoal em claro
O PCM roda em produção, sobre tráfego real ([PA06](../07-gerenciamento/perguntas.md#pa06)). O documento do cliente chega e fica só como pseudônimo (HMAC com chave em cofre). Corpos de requisição e resposta não entram no PCM: ele precisa dos metadados da chamada, não do conteúdo ([ADR-004](../05-adr/ADR-004-pseudonimizacao-do-documento.md)).

## <a id="pr06"></a>PR06 — Divergência é fato a investigar, não culpa
Uma divergência entre o que a instituição mede e o que a contraparte vai reportar não diz quem está certo. O PCM mostra os dois lados, a regra e a evidência; quem decide é a pessoa que trata a ocorrência.

## <a id="pr07"></a>PR07 — O mesmo dado dá o mesmo resultado
Com os mesmos eventos e a mesma versão das regras, o PCM produz as mesmas ocorrências e os mesmos indicadores. Toda ocorrência guarda a versão da regra que a gerou, e uma regra nova pode reprocessar o passado ([ADR-005](../05-adr/ADR-005-regras-versionadas-e-reprocessamento.md)).

## <a id="pr08"></a>PR08 — Anonimato das instituições na documentação
A documentação, os exemplos e os testes não citam participantes reais. A dona da plataforma é "a instituição" ou "Instituição A"; as demais têm nomes fictícios, como "Banco Alfa".
