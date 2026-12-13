# ADR 0001 — Elevação por operação (asInvoker)

## Contexto
Rodar o app inteiro como Administrador aumenta a superfície de ataque (scraping HTTP, parsing de HTML, WUA) e piora a UX (UAC em toda abertura).

## Decisão
O manifesto usa `asInvoker`. Operações de escrita enviam um pedido serializado para uma instância elevada do próprio executável (`--elevated-run <request> <result>`), que executa, grava o resultado em arquivo temporário e encerra. O host elevado não aplica instância única.

## Consequências
- Leitura funciona sem UAC; escrita pede UAC só quando necessário.
- Complexidade de IPC via arquivo temporário + tratamento de timeout/cancelamento UAC.
- Fluxo testável (`ElevatedOperationRunnerTests`) com launcher fake.
