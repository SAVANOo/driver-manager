# Fixtures do Microsoft Update Catalog

Snapshots reais e versionados do Microsoft Update Catalog, capturados em 2026-12-14 para testes offline do parser (`UpdateCatalogHtmlParser`).

| Arquivo | Origem |
| --- | --- |
| `search-nvidia-display.html` | `GET https://www.catalog.update.microsoft.com/Search.aspx?q=PCI%5CVEN_10DE%26DEV_28E1` |
| `search-intel-graphics.html` | `GET https://www.catalog.update.microsoft.com/Search.aspx?q=PCI%5CVEN_8086%26DEV_A7AB` |
| `search-realtek-network.html` | `GET https://www.catalog.update.microsoft.com/Search.aspx?q=PCI%5CVEN_10EC%26DEV_8168` |
| `search-amd-display.html` | `GET https://www.catalog.update.microsoft.com/Search.aspx?q=PCI%5CVEN_1002%26DEV_15BF` |
| `search-intel-system.html` | `GET https://www.catalog.update.microsoft.com/Search.aspx?q=PCI%5CVEN_8086%26DEV_7AD0` |
| `download-dialog-nvidia.html` | `POST https://www.catalog.update.microsoft.com/DownloadDialog.aspx` com `updateIDs` do Update ID `e327bcdb-6b90-45f5-9c97-76143c58bb66` |

Os testes leem apenas estes arquivos locais; nenhum teste de parser executa requisições de rede.
