# SDD — Sistema de Gestão de Pagamentos de Dívidas

## 1. Visão Geral
Sistema para substituir o controle de dívidas hoje feito no papel. Gerencia devedores, dívidas (avulsas e parceladas), parcelas, pagamentos (totais e parciais), notificações via WhatsApp e relatórios. Uso individual: cada conta enxerga apenas os próprios dados.

São dois aplicativos sobre as mesmas regras de negócio:
- **Desktop (WPF, .NET 10):** o app completo, com a automação do WhatsApp Web (Playwright).
- **Celular (PWA em Blazor WebAssembly):** instalado pelo navegador, sem loja de aplicativos. Tem as telas de dados e envia cobranças por link `wa.me`.

Os dados ficam em um arquivo **SQLite local** (modo padrão, só no PC) ou no **Supabase** (nuvem), que permite ver o mesmo saldo no PC e no celular. A migração para o Supabase está descrita em [Spec-Migracao-Supabase.md](Spec-Migracao-Supabase.md).

## 2. Objetivos
- Registrar devedores com nome, telefone (WhatsApp) e e-mail opcional.
- Registrar dívidas avulsas e parceladas com valor emprestado, vencimentos e observações.
- Controlar status de parcelas: pendentes, pagas parcialmente, pagas e atrasadas.
- Registrar pagamentos totais ou parciais por parcela, com multa por atraso.
- Avisar o devedor (lembrete, vencimento e atraso) via WhatsApp.
- Avisar o usuário, dentro do app, quando um pagamento for registrado.
- Exibir relatórios: resumo financeiro, parcelas em atraso e histórico de pagamentos.
- Permitir o mesmo controle pelo celular, com os mesmos saldos do PC.

## 3. Escopo
### Incluído
- CRUD de devedores e dívidas; geração automática de parcelas ao criar a dívida.
- Registro e exclusão de pagamentos; renovação de parcela com juros; alteração da taxa de juros; cancelamento de dívida.
- Fila de notificações com envio individual, em lote e **envio automático no desktop** ao abrir o app.
- Dashboard com resumo e lista de atrasados.
- Configurações de notificação.
- Login por e-mail e senha quando os dados ficam no Supabase.
- PWA para celular com dívidas, devedores, avisos e ajustes.

### Fora de escopo
- Cobrança automática ou integração com gateways de pagamento.
- Envio automático de WhatsApp por API oficial (Cloud API, Twilio etc.) e envio sem o PC ligado. Pode ser avaliado numa fase futura.
- Notificação externa (WhatsApp/push) ao usuário quando um pagamento é registrado: apenas aviso dentro do app.
- Modo offline (com o Supabase os apps exigem internet).
- Cadastro de novos usuários pelos apps (a conta é criada no painel do Supabase) e papéis de acesso.
- Exportação e impressão (fase futura).

## 4. Arquitetura

### 4.1 Projetos da solution (Clean Architecture)
| Projeto | Responsabilidade |
|---|---|
| `GestaoPagamentos.Domain` | Entidades (`Entity<TId>`), enums e regras de domínio (juros, parcelas, multa, status). Sem dependências. |
| `GestaoPagamentos.Application` | Serviços de caso de uso por feature (`DevedorService`, `DividaService`, `PagamentoService`, `NotificacaoService`, `ConfiguracaoService`, `RelatorioService`), `Result`, DTOs e abstrações (`IUnitOfWorkFactory`, `IUnitOfWork`, repositórios, `IClock`, `ILauncher`, `IAuthService`, `ISessionStore`, `IWhatsAppAutomationService`). Referencia o Domain. |
| `GestaoPagamentos.Infrastructure` | Armazenamento SQLite com EF Core (`AppDbContext`, mapeamentos, repositórios, `EfUnitOfWork`, migrações), automação do WhatsApp Web (`PlaywrightWhatsAppService`) e a escolha do armazenamento e do login por configuração (`AddInfrastructure`). |
| `GestaoPagamentos.Nuvem` | Acesso ao Supabase: login (`SupabaseAuthService`), leitura e gravação por REST (`ClienteSupabase`, `SupabaseUnitOfWork`) e mapeamento entre entidades e linhas. Usado pelo WPF e pelo PWA. |
| `GestaoPagamentos.Wpf` | Views, ViewModels (CommunityToolkit.Mvvm), navegação, login, envio automático (`NotificacaoAutoEnvioService`), `ProcessLauncher`. |
| `GestaoPagamentos.Pwa` | App do celular em Blazor WebAssembly (PWA com manifest e service worker), reaproveitando Domain, Application e Nuvem. |
| `GestaoPagamentos.Tests` | Projeto único de testes (xUnit), pastas por camada e feature, rodando sobre SQLite em memória. |

### 4.2 Dependências
```
Wpf ──► Application ──► Domain
Pwa ──► Application, Nuvem
Nuvem ──► Application
Infrastructure ──► Application, Nuvem
Wpf ──► Infrastructure   (App.xaml.cs, chamando AddInfrastructure)
Tests ──► Application, Domain, Infrastructure, Nuvem
```

### 4.3 Vertical slice por feature
Features: `Devedores`, `Dividas`, `Pagamentos`, `Notificacoes`, `Relatorios`, `Configuracoes`, `Autenticacao`, mais `Common` para o compartilhado. Cada projeto organiza as pastas por feature (não por tipo técnico). Namespaces seguem as pastas.

### 4.4 Entidades e Ids
- `Entity<TId>` em `Domain/Common`, com igualdade por Id.
- Id é `Guid` gerado no domínio com `Guid.CreateVersion7()`.
- `Divida` é a raiz do agregado, contendo `Parcela` e `Pagamento`.

### 4.5 Serviços de caso de uso e dados
- Cada operação abre uma unidade de trabalho (`IUnitOfWorkFactory.CriarAsync`), usa os repositórios e grava de uma vez com `SalvarAsync`. A Application só conhece essas interfaces: SQLite e Supabase são trocados sem mudar os serviços.
- Os serviços retornam `Result`/`Result<T>` e são injetados direto nos ViewModels do WPF e nas páginas do PWA. Tempo via `IClock`.
- As regras de negócio ficam em C#, no Domain. O banco só guarda os dados.

### 4.6 Armazenamento e login
Escolhidos por configuração (`Armazenamento:Modo` e `Autenticacao:Modo`):

| Armazenamento | Login | Observação |
|---|---|---|
| `Sqlite` (padrão) | `Nenhuma` | Arquivo local, abre direto. Sem multiusuário. |
| `Supabase` | `Supabase` | Dados na nuvem, login por e-mail e senha. `Armazenamento:Modo = Supabase` exige `Autenticacao:Modo = Supabase`. |

### 4.7 Tecnologias
- .NET 10, WPF com CommunityToolkit.Mvvm, Blazor WebAssembly.
- Microsoft.Extensions.DependencyInjection / Hosting / Configuration / Logging.
- EF Core + SQLite (migrações aplicadas na inicialização) e Supabase (Postgres, Auth e RLS).
- Microsoft.Playwright (WhatsApp Web, só no desktop).
- Cultura pt-BR.

## 5. Modelo de Domínio

### Devedor
| Campo | Tipo | Observação |
|---|---|---|
| Id | Guid | PK (v7, gerado no domínio) |
| Nome | string | obrigatório |
| Telefone | string | WhatsApp; normalizado com DDI 55 |
| Email | string | opcional |
| Observacao | string | opcional |

### Divida
| Campo | Tipo | Observação |
|---|---|---|
| Id | Guid | PK (v7, gerado no domínio) |
| DevedorId | Guid | FK |
| Descricao | string | obrigatório |
| ValorEmprestado | decimal | > 0; valor entregue ao devedor |
| TaxaJuros | decimal | padrão 0,30 (30%), aplicada na criação; pode ser alterada |
| ValorTotal | decimal | **Valor a receber** = ValorEmprestado × (1 + TaxaJuros) |
| DataEmprestimo | date | dia da criação da dívida |
| DataPrimeiroVencimento | date | base para gerar parcelas |
| Tipo | enum | Avulsa, Parcelada |
| QuantidadeParcelas | int | 1 para avulsa |
| Status | enum | Ativa, Quitada, Cancelada |
| Observacao | string | opcional |

### Parcela
| Campo | Tipo | Observação |
|---|---|---|
| Id | Guid | PK (v7, gerado no domínio) |
| DividaId | Guid | FK |
| Numero | int | sequencial a partir de 1 |
| ValorPrevisto | decimal | |
| DataVencimento | date | |
| Pagamentos | lista | |

Status da parcela é **calculado** na data de hoje (não persistido):
- `Paga`: saldo (principal e multa) zerado após os pagamentos.
- `Atrasada`: com saldo e `DataVencimento < hoje`.
- `PagaParcial`: com pagamento, com saldo e ainda não vencida.
- `Pendente`: demais casos.

### Pagamento
| Campo | Tipo | Observação |
|---|---|---|
| Id | Guid | PK (v7, gerado no domínio) |
| ParcelaId | Guid | FK; o pagamento pertence sempre a uma parcela |
| Valor | decimal | > 0 |
| DataPagamento | date | |
| Observacao | string | opcional |

### Notificacao
| Campo | Tipo | Observação |
|---|---|---|
| Id | Guid | PK (v7, gerado no domínio) |
| DevedorId | Guid | FK |
| ParcelaId | Guid? | FK |
| Tipo | enum | Lembrete, Atraso, PagamentoRecebido, Vencimento |
| Mensagem | string | texto gerado a partir do template, editável |
| DataGeracao | datetime | |
| DataEnvio | datetime? | preenchida ao enviar |
| Status | enum | Pendente, Enviada, Ignorada, Descartada |

### Configuracao
| Campo | Tipo | Observação |
|---|---|---|
| DiasAntecedenciaLembrete | int | padrão 3 |
| IntervaloEnvioLoteMs | int | padrão 1500 |
| TemplateLembrete | string | placeholders: `{Nome}`, `{Valor}`, `{Vencimento}`, `{Descricao}` |
| TemplateAtraso | string | mesmos placeholders |

No Supabase existem seis tabelas (`devedores`, `dividas`, `parcelas`, `pagamentos`, `notificacoes`, `configuracoes`), todas com a coluna `user_id` e RLS `user_id = auth.uid()`. Os scripts estão em `db/supabase/`.

## 6. Regras de Negócio
1. Ao criar a dívida, informa-se o **valor emprestado**; o sistema aplica **30% de juros** na hora e o **valor a receber** (`ValorTotal`) é `emprestado × 1,30` (ex.: R$ 1.000 → R$ 1.300). Parcelas e pagamentos usam o valor a receber. A taxa pode ser alterada depois; as parcelas ainda sem pagamento são recalculadas.
2. Dívida **Avulsa** gera exatamente 1 parcela com o valor a receber.
3. Dívida **Parcelada** gera N parcelas mensais consecutivas a partir do primeiro vencimento sobre o valor a receber. A última parcela absorve a diferença de arredondamento.
4. Pagamento parcial é permitido; cada pagamento deve ser maior que zero e não pode exceder o saldo restante da parcela na data informada, incluindo a multa devida.
5. Dívida passa a **Quitada** quando todas as parcelas estiverem pagas.
6. Dívida **Cancelada** não aceita novos pagamentos e descarta as notificações pendentes.
7. Excluir pagamento recalcula o status da parcela e da dívida.
8. Multa por atraso: acréscimo diário simples de 15% sobre o valor original da parcela (`ValorPrevisto`, já incluindo os juros iniciais), arredondado para centavos a cada dia após o vencimento. Não há capitalização da multa; pagamentos parciais não alteram a base diária. O acréscimo do dia ocorre antes dos pagamentos daquela data; pagamentos abatem primeiro a multa acumulada e depois o principal. A quitação completa interrompe novos acréscimos. Exemplo: parcela de R$ 1.300 acrescenta R$ 195 por dia; sem pagamentos, os saldos no primeiro e no segundo dia de atraso são R$ 1.495 e R$ 1.690. Valores restantes exibidos são calculados na data atual (`IClock.Hoje`); não há persistência da multa.
9. Devedor com dívidas ativas não pode ser excluído.
10. **Renovar com juros:** na parcela escolhida, cobra os juros e adia o vencimento em 30 dias.

## 7. Notificações

### 7.1 Canais de envio
- **Desktop, automático:** ao abrir o WPF, as notificações pendentes de **Atraso** e **Vencimento** são enviadas pelo WhatsApp Web, via Playwright, com `IntervaloEntreEnvios` (40 s) entre mensagens. Lembretes ficam para envio manual.
- **Desktop, manual:** a tela de Notificações envia um item (ou o lote de atrasados) abrindo o link `https://wa.me/<telefone>?text=<mensagem codificada>`.
- **Celular:** o PWA lista os avisos e abre a conversa pelo link `wa.me` com a mensagem pronta; o usuário toca em enviar no WhatsApp. Navegadores de celular bloqueiam abertura assíncrona de janelas, por isso o botão é um link comum.
- O envio automático usa uma conta pessoal do WhatsApp por automação, o que pode violar os termos do serviço e há risco de bloqueio do número. A alternativa é usar apenas o envio manual por `wa.me`.

### 7.2 Geração da fila
- Executada pelo auto-envio do WPF ao abrir o app e pelo botão de gerar na tela de Avisos do PWA. Não há geração periódica em segundo plano.
- **Atraso:** parcela não quitada vencida há pelo menos 2 dias (`NotificacaoService.DiasDeAtrasoParaAviso`). No dia seguinte ao vencimento não é gerado aviso nenhum; a parcela já conta como atrasada e com multa, só o aviso espera.
- **Vencimento:** parcela não quitada que vence hoje.
- **Lembrete:** parcela não quitada que vence depois de hoje, em até `DiasAntecedenciaLembrete` dias.
- Sem duplicidade por (ParcelaId, Tipo), em qualquer status: itens `Ignorada` ou `Enviada` não são regenerados.
- Gerar atraso descarta lembretes pendentes da parcela. Parcela quitada ou dívida cancelada: notificações `Pendente` dela passam a `Descartada`.
- A mensagem é gerada a partir do template e fica congelada na notificação; alterar o template não reescreve as mensagens existentes.

### 7.3 Login do WhatsApp Web (envio automático)
- A sessão do WhatsApp Web fica no perfil do Chromium em `%APPDATA%\GestaoPagamentos\WhatsAppProfile`. Na primeira vez, e quando a sessão expira, o navegador abre visível para escanear o QR Code (espera de até 2 minutos).
- Antes de enviar, o app confirma o login uma única vez. Com login, mostra o toast "WhatsApp autenticado com sucesso" e começa o envio. Sem login, não tenta nenhum aviso, mantém todos pendentes e mostra um popup pedindo para abrir e fechar o aplicativo para autenticar o número.
- Detalhes da automação em `WHATSAPP_AUTOMATION.md` e `WHATSAPP_SESSION_SETUP.md`.

### 7.4 Envio individual e em lote
- A tela de Notificações lista as pendentes (devedor, parcela, valor, mensagem editável). Botões **Enviar** (marca `Enviada`) e **Ignorar**.
- **Enviar todos os atrasados:** vale apenas para `Atraso` pendente. Abre confirmação listando devedor, valor e telefone; itens sem telefone válido são destacados e pulados. Envia um a um com intervalo `IntervaloEnvioLoteMs`, com progresso e possibilidade de cancelar, usando a mensagem atual de cada item.

### 7.5 Pagamento recebido
Ao registrar um pagamento, o app exibe um toast e registra uma notificação informativa (`PagamentoRecebido`) no histórico. Não há envio externo.

### 7.6 Indicadores
Selo com o número de pendências no menu (WPF) e nas abas (PWA).

### 7.7 Telefone
Normalização: remover caracteres não numéricos e prefixar `55` quando ausente. Telefone inválido bloqueia o envio daquele item.

## 8. Telas

### 8.1 Desktop (WPF)
1. **Login** (quando os dados ficam no Supabase).
2. **Dashboard**: cards (total a receber, recebido, em atraso) e lista de parcelas atrasadas.
3. **Devedores**: listagem, cadastro, edição e exclusão.
4. **Dívidas**: listagem com filtros por status/devedor e cadastro de dívida avulsa/parcelada.
5. **Detalhe da Dívida**: parcelas com status, registrar e excluir pagamento, renovar com juros, histórico.
6. **Notificações**: fila, envio individual, envio em lote dos atrasados, histórico.
7. **Logs**: registro em memória das execuções, incluindo a automação do WhatsApp.
8. **Configurações**: antecedência do lembrete, intervalo do envio em lote e templates.

Navegação lateral com selo de pendências de notificação.

### 8.2 Celular (PWA)
Abas **Início**, **Dívidas**, **Devedores**, **Avisos** e **Ajustes**, mais o login.
- **Início:** resumo e parcelas atrasadas, com atalho para a dívida.
- **Dívidas:** cartões com emprestado, total, falta pagar, progresso, data do empréstimo e prazo colorido; filtro por status e por devedor. O detalhe mostra o saldo com multa, juros, datas (emprestado, 1º e último vencimento), contato por WhatsApp e ligação, parcelas em calendário, pagamentos, renovação com juros, ajuste da taxa e cancelamento. A tela de nova dívida simula o total com juros e o cronograma de parcelas antes de salvar.
- **Devedores:** totais por pessoa (dívidas ativas, emprestado, falta pagar, próximo vencimento), atalhos para as dívidas e o WhatsApp, cadastro e edição.
- **Avisos:** gerar, enviar (link `wa.me`), ignorar e histórico.
- **Ajustes:** configurações de notificação e saída da conta.

## 9. Relatórios
- Resumo: total a receber, recebido, em atraso, contagem por status.
- Parcelas atrasadas com devedor e telefone.
- Histórico de pagamentos por dívida e por devedor.
Consultas feitas por `RelatorioService`, sobre as unidades de trabalho.

## 10. Configuração

### 10.1 Desktop
- `appsettings.json` do WPF traz o padrão (SQLite, sem login), `WhatsAppAutomation` (timeouts, atrasos, `IntervaloEntreEnvios`) e as chaves `Armazenamento`, `Autenticacao` e `Supabase`.
- A configuração da máquina fica fora do repositório em `%LOCALAPPDATA%\GestaoPagamentos\appsettings.Local.json`, que sobrescreve o padrão. Exemplo para usar o Supabase:
  ```json
  {
    "Autenticacao": { "Modo": "Supabase" },
    "Armazenamento": { "Modo": "Supabase" },
    "Supabase": { "Url": "https://SEU-PROJETO.supabase.co", "AnonKey": "CHAVE-PUBLICAVEL" }
  }
  ```
- O banco SQLite fica em `%LOCALAPPDATA%\GestaoPagamentos\gestao_pagamentos.db`; as migrações são aplicadas na inicialização. Dados do SQLite não são migrados automaticamente para o Supabase.

### 10.2 Celular
- `GestaoPagamentos.Pwa/wwwroot/appsettings.json` recebe `Supabase:Url` e `Supabase:AnonKey`.
- Os apps usam apenas a chave **publicável**. A chave de serviço (`service_role`) nunca vai para o código nem para arquivos de configuração dos apps.

## 11. Banco de Dados
- **SQLite:** EF Core, acessado exclusivamente pela camada Infrastructure.
- **Supabase:** Postgres com Auth e RLS por `user_id = auth.uid()`; scripts em `db/supabase/` (`01_schema.sql`, `02_funcoes.sql`). Gravações compostas passam pela função `aplicar_mudancas`.
- No plano gratuito o projeto é pausado após cerca de 7 dias sem uso e precisa ser restaurado pelo painel.

## 12. Backup e Distribuição

### 12.1 Backup
- **SQLite:** feche o app e copie a pasta `%LOCALAPPDATA%\GestaoPagamentos`.
- **Supabase:** use os backups do próprio projeto (a disponibilidade depende do plano) ou exporte as tabelas pelo painel.

### 12.2 Empacotamento
- Desktop: `dotnet publish GestaoPagamentos.Wpf -c Release -r win-x64 --self-contained -o publish`.
- Celular: publicar o PWA em um host estático com HTTPS (por exemplo Cloudflare Pages). O iPhone só instala o PWA por HTTPS ("Adicionar à Tela de Início"). A publicação ainda não foi feita.

## 13. Testes
- xUnit sobre SQLite em memória, com relógio fixo; os testes usam apenas a API pública dos serviços.
- Com `GESTAO_TESTES_ARMAZENAMENTO=Supabase`, os mesmos testes rodam contra a conta de teste no Supabase (`db/tools/rodar-testes-supabase.ps1`). **Cada teste apaga todos os dados da conta de teste**, cujo e-mail precisa começar com `teste@`.

## 14. Pontos em Aberto
- Publicação do PWA com HTTPS e teste de instalação no iPhone.
- Plano do Supabase em produção (o gratuito pausa por inatividade) e quem é dono do projeto.
- Manter ou não a automação do WhatsApp Web, pelo risco de bloqueio do número.
- Envio automático sem o PC ligado (exigiria a API oficial do WhatsApp e gerar os avisos no servidor).
- Repetir lembretes de atraso (hoje há um aviso por parcela e tipo).
- Agendamento automático do backup.
