# Research: Desempenho das transmissoras

## R1. Sem a tabela por minuto alimentada por MV
- **Decisão:**
  - `desempenho_minuto` (`AggregatingMergeTree` por *materialized view*), prevista no modelo de dados, não é criada.
  - O worker recalcula `desempenho_dia` a partir de `eventos_medicao FINAL`, dia a dia.
  - Os minutos são agregados na consulta e não são guardados.
- **Motivo:** a MV dispara a cada insert. O consumidor é "pelo menos uma vez" e o Coletor reenvia o lote em 429, 503 ou falha de rede, então um mesmo `eventId` pode entrar duas vezes. A tabela bruta elimina a duplicata na fusão (`ReplacingMergeTree`), mas a MV já somou as duas, e o SC-004 ("reenviar não muda nenhum número") quebraria. Recalcular do `FINAL` é exato e repetível (constituição VII).
- **Custo:** cada rodada lê os dias tocados desde a anterior: o dia corrente e os dias de eventos atrasados. No local, isso são dezenas de milhares de linhas. Em produção, a leitura do dia corrente pode pesar. O passo seguinte seria recalcular só a hora tocada, e o teste de carga (PA28) decide.
- **Alternativas:** `CollapsingMergeTree` com cancelamento foi descartada, porque exige saber no consumidor se o evento é novo. Deduplicar no ingestor com Redis também foi descartada: é uma peça a mais, e o MQD só tem Redis por causa da cota de amostras.

## R2. Uma regra, um lugar
- **Decisão:** as regras ficam em `Pcm.Dominio/Desempenho`:
  - a classificação do status: sucesso, erro, recusa, limite ou excluída;
  - a disponibilidade do minuto e do dia;
  - a posição do P95;
  - o SLA por classe;
  - a situação do dia e do mês;
  - as VAL apontadas.
  
  O SQL só deduplica, filtra o recorte (RN48) e agrupa por minuto, status, `outcome` e "tempo válido". Quem classifica cada grupo é o domínio. O P95 sai do SQL, com a posição dada pelo domínio (`Percentil.ExpressaoSqlDaPosicao`), e um teste de integração confere o SQL contra o domínio.
- **Motivo:** se a regra mudar (PA23), muda num lugar só, coberto 100% por testes.

## R3. Arredondamento
- **Decisão:** `i95 = (19 × n + 10) div 20`, em inteiros, com o meio arredondado para cima. O mínimo de dias conformes do mês é `(9 × d + 5) div 10`.
- **Motivo:** em ponto flutuante, `0,95 × 30` dá 28,4999…, e o `round` do ClickHouse arredonda o meio para o par. Com inteiros, o resultado é o mesmo no SQL e no C#. Para 10.555 chamadas, a conta dá 10.027, como no cenário.

## R4. Dias a recalcular
- **Decisão:**
  - a cada 30 s, o worker lê os dias com `received_at` depois da última marca (menos 1 minuto de folga);
  - o dia corrente entra sempre;
  - na partida, a marca é "90 dias atrás";
  - a marca fica na memória, então o worker que reinicia recalcula 90 dias, o que é barato no local.
- **Motivo:** o SC-002 (até 2 minutos) e o evento atrasado de até 7 dias.

## R5. Nível transmissora
- **Decisão:** `desempenho_dia` guarda também uma linha por transmissora e dia (`nivel` = `transmissora`), com os minutos de todos os endpoints juntos. Dela saem a disponibilidade do mês e a longa da transmissora.
- **Motivo:** é a média dos minutos da transmissora, e não a média das médias dos endpoints. É mais perto do "% de tempo no ar" do painel oficial.

## R6. Situação do mês e "em risco"
- **Decisão:**
  - **conforme:** dias conformes ≥ `(9d+5) div 10` e nenhum dia não conforme;
  - **não conforme:** o resto;
  - **em risco:** só com o mês aberto, sem dia não conforme e com os dias dentro da tolerância acima de 10% dos dias com situação (VAL-66).
  
  Na lista de transmissoras:
  - `conformes`: endpoints conformes e sem risco;
  - `dentroDaTolerancia`: endpoints em risco;
  - `naoConformes`: o resto.
  
  Dia "sem SLA" não conta.
- **Motivo:** RN54 e UI10. O mês oficial não tem "tolerância"; o risco é o aviso antecipado que a instituição quer.

## R7. Tipo do erro no zoom
- **Decisão:** um grupo é `erro` (408, 5XX menos o 529, 422 e falha de conexão), `limite` (423, 429 e 529) ou `recusa` (os demais 4XX). O 2XX e as chamadas excluídas não aparecem.
