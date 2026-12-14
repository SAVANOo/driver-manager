# Spike — Limpeza de Dispositivos Fantasma (`PROD-10`)

## Objetivo

Avaliar a viabilidade e a segurança de oferecer, na Fase 3, uma limpeza de
dispositivos PnP "fantasma" (não presentes no momento da enumeração, também
chamados de desconectados/órfãos). Este cartão é apenas um spike: registra
análise de risco/segurança, desenho proposto e decisão. **Nenhum código
destrutivo foi escrito ou alterado.**

## O que é um dispositivo fantasma

Um dispositivo fantasma é uma instância PnP que permanece registrada na
Configuração do Windows (devnode + eventual `InfPath`) mas **não está presente**
fisicamente agora — por exemplo, um pendrive removido, um dock desconectado ou
um adaptador que já não está na máquina. Ele não deve ser confundido com:

- **driver ausente** (`ConfigManagerErrorCode = 28`): o dispositivo está presente e precisa de driver;
- **dispositivo desabilitado** (`ConfigManagerErrorCode = 22`): presente, apenas desabilitado pelo usuário;
- **dispositivo com falha** (`ConfigManagerErrorCode` diferente de 0/22/28/45): presente e com problema;
- **dispositivo desconectado reportado pelo SO** (`ConfigManagerErrorCode = 45`): em geral é a manifestação de um fantasma no WMI, mas a presença real precisa ser confirmada na árvore de devnodes — não basta confiar só no código de erro.

Remover um fantasma **não** é o mesmo que remover o pacote de driver do Driver
Store. O objetivo desta frente é remover apenas instâncias de dispositivo
obsoletas; pacotes de driver (`pnputil /delete-driver`) ficam fora de escopo.

## O que o código atual já oferece

| Peça existente | Relevância | Lacuna para fantasma |
| --- | --- | --- |
| `WmiPnpDataSource` (`Win32_PnPEntity`) | Já consulta `ConfigManagerErrorCode` e IDs, inclusive sem Admin | Não expõe flag explícita de presença nem datas de chegada/remoção; cobertura de não presentes varia por versão do Windows |
| `SetupApiPnpEnumerator` | Enumeração nativa rápida via SetupAPI/CfgMgr32 | Usa `DIGCF_PRESENT` (`0x2`), ou seja, **exclui** fantasmas por construção |
| `RawPnpEntity` / `Device` | Modelo de dispositivo com `DeviceId`, classe, Hardware IDs e status | Não possui `IsPresent`, `LastArrivalDate`/`LastRemovalDate` nem origem (`SWD`, `ROOT`, `USB`, etc.) |
| `DeviceStatus.Disconnected` | Mapeia `ConfigManagerErrorCode = 45` | Insuficiente para decidir remoção com segurança (falso positivo/negativo) |
| `PnpUtilBackupService` + `IRestorePointService` | Exporta driver via `pnputil /export-driver` e cria ponto de restauração | Pode ser reutilizado como pré-condição de segurança antes de qualquer remoção futura |
| `IStateRepository` + histórico/rollback | Registra operações e backups em SQLite | Não há tipo de histórico para "remoção de dispositivo" |
| `OperationAudit` / `FileOperationAuditLogger` | Auditoria estruturada de operações elevadas | Precisa de evento e sanitização específicos (InstanceId pode conter serial) |
| `IProcessRunner` | Execução de processos com timeout e captura de saída | Toda chamada a `pnputil`/`devcon` deve passar por aqui com `ArgumentList` (sem interpolação de shell) |

## Fluxo proposto (somente após plano aprovado)

### Fase A — descoberta somente leitura (pré-requisito seguro)

- Novo comando sugerido: `driver-manager devices ghosts [--json] [--min-age-days <n>]`.
- Enumera a árvore PnP **sem** o filtro `DIGCF_PRESENT` (ou via `CM_Get_Device_ID_List`/`CM_Get_DevNode_Status`), classificando presença pelo estado do devnode e conferindo equivalência com `pnputil /enum-devices /disconnected` quando disponível no SO.
- Cruza com dados de registro (classe, barramento/enumerador, INF instalado, última chegada/remoção quando acessível) e com o inventário atual.
- **Não requer Administrador** e **não altera nada**. Saída lista candidatos com motivo de inclusão/exclusão.
- Candidato só é sugerido se: não presente + idade mínima configurável + classe fora da blocklist + não é dispositivo de sistema/virtual + não tem dispositivo filho presente.

### Fase B — plano de remoção explícito e revisável

- O comando destrutivo futuro só aceita **IDs de instância explicitamente listados** por um arquivo de plano gerado na Fase A (nunca `--all` implícito, nunca "todos os fantasmas").
- `--dry-run` é o padrão obrigatório: mostra dispositivo → classe → INF → filho(s) → backup necessário → impacto estimado, sem executar remoção.
- Pré-condições fail-closed antes de cada remoção:
  1. revalidar que o devnode continua **não presente** (proteção contra TOCTOU: usuário reconectou o aparelho);
  2. revalidar que o `InstanceId` pertence exatamente à lista enumerada e tem formato esperado;
  3. exigir Administrador/UAC somente no momento da escrita;
  4. criar ponto de restauração do sistema;
  5. exportar backup do driver associado quando houver INF;
  6. confirmar interativamente (ou flag explícita em automação controlada) e registrar no histórico SQLite + auditoria.
- Remoção via `pnputil /remove-device <instanceId>` (ou API CfgMgr32 equivalente), com timeout, sem shell. **Nunca** executar `pnputil /delete-driver` nem apagar entradas de registro diretamente.
- Rollback/remediação documentados: reconectar o hardware + `pnputil /scan-devices`; reinstalar a partir do backup exportado; ponto de restauração como último recurso. Deixar claro que a remoção de devnode **não é reversível por comando de rollback** do app como a instalação de driver é.

## Análise de risco e segurança

| Risco | Impacto | Probabilidade | Mitigação obrigatória |
| --- | --- | --- | --- |
| Remover dispositivo **presente** por enumeração obsoleta ou erro 45 | Perda de função até reconectar/reinstalar driver | Média | Confirmação dupla de presença via árvore de devnodes imediatamente antes da remoção; nunca decidir só por `ConfigManagerErrorCode` |
| Remover dispositivo **crítico** (armazenamento, rede, sistema, chipset, ACPI, USB host) | Sistema sem boot, sem rede ou sem disco | Baixa/Média | Blocklist por classe/enumerador (`System`, `Processor`, `Net`, `Display`, `SCSIAdapter`, `hdc`, `Volume`, `ACPI`, `ROOT`, `SWD`, `USB` host/hub); exigir revisão humana do plano |
| Remover **pai** de hierarquia com filhos presentes | Remoção em cascata de dispositivos ativos | Baixa | Excluir candidatos com filhos presentes; mostrar árvore no `--dry-run` |
| Usuário remover dock/Bluetooth/periférico temporariamente ausente | Perda de pareamento/configuração e retrabalho | Média | Idade mínima configurável, confirmação explícita, backup/ponto de restauração e lista de exclusão do usuário |
| TOCTOU entre plano e execução | Remoção de hardware reconectado | Média | Revalidação de presença e identidade por item imediatamente antes de cada remoção; abortar em divergência |
| Injeção de argumentos/InstanceId malicioso | Execução indevida em processo elevado | Baixa | Validar contra enumeração real, usar `ProcessStartInfo.ArgumentList`, rejeitar caracteres/formatos inválidos, sem shell |
| Remoção acidental de pacote de driver do Driver Store | Perda de driver para outros dispositivos ativos | Baixa | Escopo estrito de `/remove-device`; proibir `/delete-driver` no código desta frente |
| Perda de rastreabilidade/forense | Impossível auditar o que foi removido | Média | Auditoria e histórico com InstanceId sanitizado, classe, INF, resultado e pré-condições; sem telemetria externa |
| Exposição de serial/IDs em logs e exportações (LGPD) | Vazamento de dados locais | Média | Logs locais sanitizados; exportação explícita avisando que contém IDs de hardware; nenhum upload |
| Execução em massa sem revisão | Danos amplos e difíceis de reverter | Baixa | Sem `--all` destrutivo; plano por arquivo com allowlist explícita; confirmação obrigatória |
| `pnputil /remove-device` indisponível em versões antigas do Windows | Falha de compatibilidade | Média | Detectar suporte na Fase A e falhar fechado com orientação; não cair para edição direta de registro |
| `devcon`/ferramentas externas não assinadas | Supply chain / privilégio | Baixa | Não empacotar binários de terceiros; usar apenas `pnputil.exe` do próprio Windows ou P/Invoke documentado |

### Princípios de segurança

- **Fail-closed:** qualquer dúvida (presença incerta, classe desconhecida, filho presente, falha ao criar ponto de restauração/backup) exclui o item do plano.
- **Menor privilégio:** descoberta e `--dry-run` rodam sem Admin; elevação apenas por operação de escrita, seguindo o modelo já usado no Desktop/CLI.
- **Sem código destrutivo sem plano aprovado:** a Fase B só vira cartão de implementação depois de um plano revisado com blocklist, testes de dry-run e estratégia de rollback aceitos.
- **Sem coleta de dados do usuário:** tudo local, sem rede.

## Testabilidade futura (quando aprovado)

- Planejador puro (`GhostDevicePlanner`) recebendo snapshots de enumeração em fixtures — sem tocar no sistema real.
- Testes de exclusão por classe/enumerador/filho presente, idade mínima, presença incerta e TOCTOU (snapshot muda entre plano e execução → aborta).
- Testes de `--dry-run` garantindo zero chamadas ao executor de remoção.
- Testes de geração de argumentos (`pnputil /remove-device "<instanceId>"`) sem interpolação de shell.
- Nenhum teste de integração destrutivo no CI; validação real apenas manual em VM descartável.

## Decisão

**Viável, mas adiado.** O desenho é compatível com a arquitetura atual e reusa
backup, ponto de restauração, histórico e auditoria. Entretanto, a remoção de
dispositivos é uma operação irreversível pelo app e de alto impacto se mal
filtrada, então **não deve ser implementada agora**. Próximo passo verificável,
se priorizado: cartão próprio e aprovado para a **Fase A somente leitura**
(`devices ghosts` / `--dry-run`) com planejador testado em fixtures; a Fase B
destrutiva (remoção por allowlist explícita) exige plano aprovado separadamente e
revisão de segurança antes de qualquer código de remoção.
