# ADR 0002 — Windows Update Agent via COM

## Contexto
Drivers WHQL oficiais são distribuídos pelo Windows Update; consultar e instalar por API nativa evita scraping e mantém o fluxo oficial da Microsoft.

## Decisão
Usar `WUApiLib` (COM) em `ComWuaSearcher`/`ComWuaInstaller`, com isolamento de falhas e timeout, e um provedor `WuaCatalogProvider` que pode operar online ou com índice local.

## Consequências
- Instalação de pacotes `wua:` usa downloader/instalador nativo do Windows.
- Dependência de COM/Windows-only; testes usam interfaces (`IWuaSearcher`, `IWuaInstaller`) com fakes.
- Requer atenção a apartment/threading e falhas de COM (tratadas como provedor indisponível).
