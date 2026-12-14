# ADR 0004 — Scraping do Update Catalog isolado e cacheado

## Contexto
O Microsoft Update Catalog não expõe API JSON oficial; é preciso extrair links oficiais por Hardware ID sem tornar o app frágil.

## Decisão
Provedor isolado (`MicrosoftUpdateCatalogProvider`) com `CatalogScrapingPolicy` dedicada (HttpClient próprio por busca, timeout de 15s, corpo máximo de 2 MB, allowlist exata `catalog.update.microsoft.com`, redirects desabilitados e limite de paginação), parsing dedicado (`UpdateCatalogHtmlParser`), cache em SQLite com TTL de 24h, allowlist de host no download e tolerância a mudanças de markup (retorna vazio em vez de quebrar).

## Consequências
- Falha do catálogo não derruba os demais provedores.
- Requer fixtures versionadas para o parser e revisão periódica do markup.
- Downloads seguem a política HTTPS + allowlist (nunca executam conteúdo não verificado).
