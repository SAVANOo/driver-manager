# Style Guide — Driver Manager (`Rule 3.12`)

## 1. Direção Visual & Identidade
- **Aplicação:** Software desktop nativo Windows (WPF / .NET 9).
- **Ícone oficial:** **Silicon Core** (die de silício com trilhas geométricas PnP, traço `1.9px`, cor primária `Accent`).
- **Tipografia:**
  - Interface / Títulos: `Geist` (fallback `Segoe UI Variable`, `Segoe UI`)
  - Dados técnicos / Versões / Hardware IDs / `.inf`: `Geist Mono` (fallback `Cascadia Mono`, `Consolas`)
  - Números e métricas: `tabular-nums` obrigatório.
  - **Fontes auto-hospedadas (`Rule 8.5`):** arquivos `Assets/Fonts/*.ttf` no app (registro `pack://application:,,,/Assets/Fonts/#Geist`) e `docs/references/fonts/*.woff2` no preview; nunca CDN em runtime.
  - **Licença:** SIL Open Font License 1.1 — texto completo em `docs/references/fonts/OFL.txt` (preview) e `src/DriverManager.Desktop/Assets/Fonts/OFL.txt` (embarcado no app); redistribuição permitida mantendo o aviso de copyright.
  - **Pesos embarcados:** Regular (400), Medium (500), SemiBold (600), Bold (700); Mono: Regular, Medium, SemiBold.
  - **Fallback declarado (`TYPE-05`):** `UiFont` = `pack://application:,,,/Assets/Fonts/#Geist, Segoe UI Variable, Segoe UI`; `MonoFont` = `pack://application:,,,/Assets/Fonts/#Geist Mono, Cascadia Mono, Consolas`. A cadeia fica declarada no próprio `FontFamily` em `Themes/Controls.xaml`, então se o TTF embarcado não carregar o WPF resolve `Segoe UI Variable`/`Cascadia Mono` (e, por último, `Segoe UI`/`Consolas`) sem trocar tokens ou layout.
  - **Escala tipográfica (`Themes/Controls.xaml`):** `FontSizeCaption` = `11px` (badges, metadados, footer), `FontSizeBody` = `12px` (texto padrão, controles, subtítulos), `FontSizeTitle` = `14px` (títulos de cards, itens e estados vazios), `FontSizeDisplay` = `18px` (cabeçalhos de tela). Tamanhos literais ou fracionários são proibidos no XAML.
  - **DPI e clipping (`TYPE-05`):** `app.manifest` declara `PerMonitorV2` (`dpiAwareness`) + `true/pm` (`dpiAware`); `MainWindow` limita o tamanho inicial à área útil (`SystemParameters.WorkArea`) para não estourar a tela em 150% num monitor 1080p. Validado com screenshots da janela real renderizada em **100%, 125% e 150%** (1x/1.25x/1.5x pixels físicos, layout em DIPs) e com fallback forçado (sem `Geist`): sem clipping de texto, badges, números tabulares ou chrome; artefatos locais em `.goal/evidence/type05/` (`dpi100.png`, `dpi125.png`, `dpi150.png`, `fallback.png`). Regressão coberta por `TypographyFallbackTests` (`Controls.xaml` + manifesto + este guia).

## 2. Paletas de Cores — Obsidian Crimson (Dark & Light)

| Token | Obsidian Crimson (Dark — Padrão) | Obsidian Crimson (Light) | Uso |
| --- | --- | --- | --- |
| `Bg` | `#0F1013` | `#F3F4F6` | Fundo principal da janela |
| `Surface` | `#17181D` | `#FFFFFF` | Área principal de conteúdo |
| `Surface2` | `#1F2128` | `#ECEEF2` | Sidebar, barra de título e cards |
| `Surface3` | `#282A33` | `#E2E5EC` | Hover de itens e controles |
| `Border` | `#2F323D` | `#D4D8E1` | Bordas sutis de cards e divisórias |
| `BorderStrong` | `#454959` | `#B5BCC9` | Bordas de janela e foco secundário |
| `Text` | `#F1F2F5` | `#111318` | Texto primário |
| `Muted` | `#9BA0AE` | `#525866` | Metadados e legendas |
| `Accent` | `#D43C3C` | `#C83232` | Ação primária e item ativo |
| `AccentHover` | `#C83838` | `#AD2727` | Hover em botão primário |
| `AccentSoft` | `#291A1D` | `#FCEAEA` | Fundo de item selecionado (derivado do accent sobre o fundo) |
| `AccentText` | `#F27C7C` | `#B52626` | Texto/ícone em destaque |
| `BtnInk` | `#FFFFFF` | `#FFFFFF` | Texto sobre botão primário |
| `Ok` | `#2FB380` | `#127436` | Saudável / WHQL / Atualizado |
| `OkSoft` | `#162A24` | `#E7F6EC` | Fundo de selo/badge saudável |
| `Warn` | `#E5953F` | `#A64B08` | Atualização / Atenção |
| `WarnSoft` | `#2A2218` | `#FEF3E2` | Fundo de selo/badge de atenção |
| `Danger` | `#F27C7C` | `#BE2E2E` | Ausente / Falha / Bloqueio |
| `DangerSoft` | `#2B181B` | `#FCEAEA` | Fundo de selo/badge de falha |

> **Fonte única:** os temas `Themes/DarkTheme.xaml` e `Themes/LightTheme.xaml` devem espelhar exatamente esta tabela (teste `ThemeTokenParityTests`).

## 3. Raios Concêntricos & Regras Anti-AI-Slop (`Rule 8.0`)
- **Raios:** Janela (`RadiusWindow` = `12px`), Painéis/Cards (`RadiusCard` = `10px`), Botões/Itens/Controles (`RadiusControl` = `8px`), Badges/Chips (`RadiusBadge` = `6px`). Tokens declarados em `Themes/Controls.xaml`; `RadiusWindowTop`/`RadiusWindowBottom` cobrem o chrome superior/inferior. Valores literais de `CornerRadius` são proibidos no XAML (`RadiusTokenTests`).
- **Proibido:** emojis em UI, gradientes roxos, glow neon, botões "Ignorar" redundantes nas linhas de atualização.
- **Diferenciação clara:** todo item no Scanner exibe selo explícito **`Essencial`** ou **`Opcional`** além de **`WHQL`** quando aplicável.

## 4. Motion & Loading (`UI-06`, `UI-07`)
- **Assinatura de loading:** Silicon Core animada por `stroke-dashoffset` (die externo, núcleo e trilhas PnP), ciclo de **1.1s** (limite **≤ 1.2s**), usada no Scanner e no splash.
- **Splash de cold start (`UI-08`/`PERF-08`):** logo Silicon Core + tema aplicado antes da janela (sem flash de paleta), exibido como overlay da própria `MainWindow` por **300–750ms** (**< 800ms**), sem criar uma segunda janela WPF e sem esperar o scan assíncrono; a janela fica interativa em **< 1.5s** (`docs/performance.md`) e o scan continua em background.
- **Skeleton loaders (`UI-07`):** `Themes/SkeletonList` exibe placeholders antes do primeiro dado em Scanner, Inventário e Histórico, com altura idêntica à linha real (**64px**, **46px** e **60px** respectivamente) para zero salto de layout; pulso de **0.9s**.
- **Acessibilidade:** quando `SystemParameters.ClientAreaAnimation` está desativado no Windows (ou `prefers-reduced-motion: reduce` no preview), ícone e skeletons ficam estáticos e completos.
- **Aprovação visual:** `docs/design-preview.html` (painel de scan, seção Splash/Loading e seção Skeleton Loaders).

## 5. Auditoria de Contraste WCAG AA (`UI-10`)

> Calculado com a fórmula de luminância relativa WCAG 2.1 `(L1 + 0.05) / (L2 + 0.05)` sobre os tokens de `DarkTheme.xaml` e `LightTheme.xaml`. Todos os textos da UI usam tamanhos `11px–18px` sem negrito de "texto grande" (≥18.66px bold ou ≥24px), portanto todos os pares exigem **≥ 4.5:1**. Teste de regressão: `WcagContrastTests`.

| Par texto / fundo | Dark | Light | Resultado |
| --- | --- | --- | --- |
| `Text` / `Bg` | `16.99:1` | `16.88:1` | AA |
| `Text` / `Surface` | `15.83:1` | `18.58:1` | AA |
| `Text` / `Surface2` | `14.36:1` | `16.00:1` | AA |
| `Text` / `Surface3` | `12.77:1` | `14.73:1` | AA |
| `Text` / `AccentSoft` | `14.89:1` | `16.01:1` | AA |
| `Text` / `WarnSoft` | `13.99:1` | `16.93:1` | AA |
| `Muted` / `Bg` | `7.28:1` | `6.48:1` | AA |
| `Muted` / `Surface` | `6.78:1` | `7.13:1` | AA |
| `Muted` / `Surface2` | `6.15:1` | `6.14:1` | AA |
| `Muted` / `Surface3` | `5.47:1` | `5.65:1` | AA |
| `Muted` / `AccentSoft` | `6.38:1` | `6.14:1` | AA |
| `AccentText` / `AccentSoft` | `6.31:1` | `5.53:1` | AA |
| `BtnInk` / `Accent` | `4.66:1` | `5.31:1` | AA |
| `BtnInk` / `AccentHover` | `5.15:1` | `6.78:1` | AA |
| `Ok` / `OkSoft` | `5.67:1` | `5.25:1` | AA |
| `Ok` / `Surface` | `6.65:1` | `5.87:1` | AA |
| `Ok` / `Surface2` | `6.03:1` | `5.05:1` | AA |
| `Warn` / `WarnSoft` | `6.49:1` | `5.27:1` | AA |
| `Warn` / `Surface2` | `6.66:1` | `4.98:1` | AA |
| `Danger` / `DangerSoft` | `6.36:1` | `5.00:1` | AA |
| `Danger` / `Surface2` | `6.08:1` | `4.99:1` | AA |

**Correções aplicadas:** Dark `Accent` `#E04848 → #D43C3C` (texto branco de botão primário 4.05→4.66) e `Danger` `#E04848 → #F27C7C` (badge de falha 4.15→6.36); Light `Ok` `#15803D → #127436` (badge WHQL 4.49→5.25 e versão alvo em card 4.32→5.05), `Warn` `#B45309 → #A64B08` (aviso em card 4.32→4.98) e `Danger` `#C83232 → #BE2E2E` (texto de falha em `Surface3` 4.21→4.60). `Muted` e `AccentText` já atendiam em todos os pares usados e foram mantidos.

## 6. Alto Contraste (`A11Y-04`)

> Quando `SystemParameters.HighContrast` está ativo no Windows, o `ThemeManager` aplica
> `Themes/HighContrastTheme.xaml` com prioridade sobre a preferência salva (`dark`/`light`/`system`).
> A troca é ao vivo via `SystemParameters.StaticPropertyChanged` (`HighContrast`) e `WM_SETTINGCHANGE`.

- **Paleta:** fundo preto puro (`#000000`), texto branco (`#FFFFFF`), bordas brancas, foco/acento amarelo (`#FFFF00`), botão primário com texto preto sobre amarelo.
- **Status/badges:** `Ok` verde `#00FF00`, `Warn` amarelo `#FFFF00`, `Danger` vermelho claro `#FF8A8A` sobre fundo preto.
- **Contraste:** todos os pares texto/fundo usados na UI atingem **≥ 7:1 (WCAG AAA)** — teste `HighContrastThemeTests`.
- **Foco:** anel de foco `KeyboardFocusVisual` usa `Accent` amarelo com `2px`, visível sobre fundo preto.
- **Screenshot comparativo:** `.goal/evidence/a11y04/` (dark vs. alto contraste).

## 7. Ações Contextuais e Toast de Desfazer (`PROD-03`)

- **Menu/overflow por linha:** o Scanner expõe um único botão overflow (`⋯`, estilo `OverflowButtonStyle`) à direita da ação primária. A ação "Ignorar esta atualização" vive no `ContextMenu` temático (`ThemedContextMenuStyle` / `ThemedMenuItemStyle`), nunca como botão "Ignorar" redundante ao lado de cada linha.
- **Comportamento:** ao ignorar, o item (PackageId) sai imediatamente de `VisibleScanRows`, é persistido na tabela `ignored_updates` e o estado do scanner é recalculado (`ScanRowCount`/`UpdateAll`/empty state). O próximo scan também o exclui via ranking engine.
- **Toast de desfazer:** overlay inferior central (`Surface3` + borda `BorderStrong`, raio `10px`, `z-index` acima do conteúdo) com mensagem `UpdateIgnoredToast` e ação primária "Desfazer". Auto-dismiss em 8s; "Desfazer" restaura o item no scan e remove a chave do repositório.
- **Acessibilidade:** overflow com `AutomationProperties.Name` "Mais ações desta atualização", item de menu "Ignorar esta atualização" e toast com `AutomationProperties.Name`/`HelpText` no botão "Desfazer"; anúncio de status via `StatusAnnouncementRequested`.
- **Contraste:** toast usa `Text` sobre `Surface3` e botão primário `BtnInk` sobre `Accent` (pares já auditados no §5).

## 8. Estados da Interface (loading, vazio, erro e feedback)

- **Loading inicial:** cada lista (Scanner, Inventário e Histórico) exibe `SkeletonList` (pulso `0.9s`, respeitando `SystemParameters.ClientAreaAnimation`) com a mesma altura da linha real (`64px`, `46px`, `60px`); nenhum texto vazio aparece enquanto o skeleton está visível.
- **Vazio / em verificação (`Scanner`):** `ScanEmptyState` cobre três casos com `Surface2` + borda `Border` e raio `10px`: varredura em andamento, tudo atualizado e filtro sem resultados. Título em `FontSizeTitle`, descrição em `FontSizeBody` + `Muted`.
- **Erro:** falhas de operação não usam diálogo modal; a mensagem amigável é exibida na barra de status (`StatusText`) com `Danger`/`Muted` e anunciada via `AnnounceStatus(..., StatusAnnouncementKind.Error, ...)` para leitores de tela. Detalhes técnicos vão para o log (`AppLog.Error`).
- **Feedback contextual:** ações concluídas atualizam `StatusText` e anunciam `StatusAnnouncementKind.Completed`; o toast de desfazer (`Surface3` + `BorderStrong`, raio `10px`) aparece por `8s` e usa botão primário `Accent`/`BtnInk`.
- **Desabilitado / ocupado:** enquanto uma operação roda, o botão correspondente reflete o estado ocupado via `IsEnabled`/tooltip e o estado da tela permanece estável (sem limpar a lista atual para evitar salto de layout).
