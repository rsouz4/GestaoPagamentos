# Gestão de Pagamentos

Controle de empréstimos, parcelas, pagamentos e cobranças via WhatsApp, em dois aplicativos que compartilham os mesmos dados:

- **Desktop (WPF, Windows):** o app completo, com a automação do WhatsApp Web.
- **Celular (PWA em Blazor WebAssembly):** instalado pelo navegador (Safari no iPhone, Chrome no Android), sem loja de aplicativos. Tem todas as telas de dados e envia cobranças por link `wa.me`.

Os dados podem ficar em um arquivo SQLite local (modo padrão, só no PC) ou no **Supabase** (nuvem), que é o que permite ver o mesmo saldo no PC e no celular.

## Stack

| Camada | Tecnologia |
| --- | --- |
| Runtime | .NET 10 (`net10.0` / `net10.0-windows`) |
| Desktop | WPF + MVVM (CommunityToolkit.Mvvm 8.4) |
| Celular | Blazor WebAssembly (PWA: manifest e service worker), cultura pt-BR |
| Host / DI / Logging | Microsoft.Extensions.Hosting, DependencyInjection, Logging (provider em memória próprio) |
| Persistência | EF Core 10 + SQLite (`%LOCALAPPDATA%\GestaoPagamentos\gestao_pagamentos.db`) **ou** Supabase (Postgres + Auth + RLS) |
| Automação WhatsApp | Microsoft.Playwright 1.64 (só no desktop) |
| Testes | xUnit 2.9, Moq 4.21, coverlet |

## Arquitetura

```
GestaoPagamentos.Domain          Entidades, enums e regras de cálculo puras
GestaoPagamentos.Application     Casos de uso e abstrações (IClock, repositórios)
GestaoPagamentos.Infrastructure  EF Core/SQLite, migrations, integração Playwright
GestaoPagamentos.Nuvem           Acesso ao Supabase (login e leitura/gravação por REST), usado pelo WPF e pelo PWA
GestaoPagamentos.Wpf             Shell, Views/ViewModels por feature, composição do Host
GestaoPagamentos.Pwa             App do celular (Blazor WebAssembly) reaproveitando Domain, Application e Nuvem
GestaoPagamentos.Tests           Testes unitários
db/supabase                      Scripts SQL do banco (tabelas, RLS e funções)
```

Telas do desktop: **Dashboard**, **Devedores**, **Dívidas**, **Notificações**, **Logs** e **Configurações**.

Telas do celular (abas): **Início**, **Dívidas**, **Devedores**, **Avisos** e **Ajustes**.
- **Dívidas:** cartões com emprestado, total, falta pagar, progresso, data do empréstimo e prazo colorido; filtro por status e por devedor. O detalhe mostra o saldo com multa, juros, datas (emprestado, 1º e último vencimento), contato por WhatsApp/ligação, parcelas em calendário, pagamentos, renovação com juros, ajuste da taxa e cancelamento.
- **Devedores:** totais por pessoa (dívidas ativas, emprestado, falta pagar, próximo vencimento) e atalhos para as dívidas e o WhatsApp.
- **Nova dívida:** simulação do total com juros e do cronograma de parcelas antes de salvar.

## Dados na nuvem (Supabase)

- Seis tabelas (`devedores`, `dividas`, `parcelas`, `pagamentos`, `notificacoes`, `configuracoes`), todas com RLS por `user_id = auth.uid()`: cada conta enxerga só os próprios dados. Scripts em `db/supabase/` (`01_schema.sql`, `02_funcoes.sql`).
- As regras de negócio (juros, multa, status) ficam em C# no Domain. O banco só guarda os dados; as gravações compostas passam pela função `aplicar_mudancas`.
- Os aplicativos usam a chave **publicável** (anon) do Supabase. Nunca coloque a chave de serviço (`service_role`) no código nem em arquivos de configuração dos apps.
- Login por e-mail e senha. Exige internet; não há modo offline.
- No plano gratuito o projeto é pausado após cerca de 7 dias sem uso; é preciso restaurá-lo pelo painel do Supabase.
- Detalhes da migração e decisões: [docs/Spec-Migracao-Supabase.md](docs/Spec-Migracao-Supabase.md).

### Configuração local do desktop

O `appsettings.json` do WPF traz o padrão (SQLite, sem login). Para usar o Supabase, crie `%LOCALAPPDATA%\GestaoPagamentos\appsettings.Local.json` (fica fora do repositório):

```json
{
  "Autenticacao": { "Modo": "Supabase" },
  "Armazenamento": { "Modo": "Supabase" },
  "Supabase": { "Url": "https://SEU-PROJETO.supabase.co", "AnonKey": "SUA-CHAVE-PUBLICAVEL" }
}
```

`Armazenamento:Modo = Supabase` exige `Autenticacao:Modo = Supabase`. Os dados antigos do SQLite não são migrados automaticamente. O PWA lê a URL e a chave de `GestaoPagamentos.Pwa/wwwroot/appsettings.json`.

## Regras de negócio

### Juros iniciais
- `valor_a_receber = valor_emprestado × 1,30`, aplicado **uma única vez** na criação.
- Valores em centavos; arredondamento a 2 casas. Diferença de centavos vai para a última parcela (ex.: R$ 130,00 / 3 → 43,33 · 43,33 · 43,34).
- Vencimentos mensais a partir do primeiro; se o dia não existir no mês, usa o último dia. Sem ajuste para feriados/fins de semana.

### Multa por atraso
- Atraso a partir do dia seguinte ao vencimento, em dias corridos.
- Multa diária **simples de 15% sobre o valor original da parcela** (já com juros), sem capitalização e sem incidir sobre multas acumuladas.
- Pagamentos parciais **não reduzem a base** da multa.
- Ex.: parcela de R$ 1.300,00 → +R$ 195,00/dia (1.495,00 → 1.690,00 → 1.885,00).
- Percentuais não são editáveis pela UI.

### Pagamentos
- Registrados por parcela; valor > 0 e ≤ saldo na data informada. Sem rateio entre parcelas.
- Ordem de abatimento: **multa acumulada → principal**. Multa do dia é calculada antes do abatimento.
- Exclusão de pagamento recalcula saldos (pode reabrir dívida quitada). Não há estorno bancário.

### Status
| Parcela | Regra |
| --- | --- |
| Pendente | Não vencida e sem pagamento (inclui o dia do vencimento) |
| Paga parcial | Com pagamento, saldo > 0 e não vencida |
| Atrasada | Vencida com saldo > 0 |
| Paga | Saldo zerado |

| Dívida | Regra |
| --- | --- |
| Ativa | Possui parcela em aberto |
| Quitada | Todas as parcelas pagas |
| Cancelada | Bloqueia pagamentos/exclusões, descarta notificações pendentes e sai dos totais do Dashboard. Não reativável |

### Devedores
- Nome obrigatório; telefone com DDD necessário para notificações.
- Exclusão bloqueada se houver dívidas ativas.

### Dashboard
- **A receber**: saldo atualizado (com multas) das dívidas ativas. **Em atraso** é um subconjunto de *A receber*.
- **Recebido**: pagamentos de dívidas não canceladas.

### Notificações (WhatsApp)
- **Lembrete**: parcelas com vencimento entre hoje e `N` dias (padrão 3). **Vencimento**: parcelas que vencem hoje. **Atraso**: parcelas vencidas há 2 dias ou mais (no dia seguinte ao vencimento não sai aviso; a multa já corre).
- Uma notificação por tipo/parcela; gerar atraso descarta lembretes pendentes; quitação descarta pendentes.
- A mensagem é congelada na geração; marcada como enviada ao abrir a conversa (não confirma entrega/leitura).
- Envio em lote com intervalo configurável (padrão 1.500 ms), ignora telefones inválidos; cancelável.
- **Envio automático (desktop):** ao abrir o WPF, as notificações de **Atraso** e **Vencimento** pendentes são enviadas pelo WhatsApp Web via Playwright, com 40 s entre mensagens (`WhatsAppAutomation:IntervaloEntreEnvios`). Por isso o PC só precisa estar ligado para processar a fila. Antes de enviar, o app confirma que o WhatsApp Web está logado; se não estiver (por exemplo, o QR Code não foi escaneado em 2 minutos), nenhum aviso é tentado e todos continuam pendentes para a próxima abertura. Na primeira vez, e quando a sessão guardada expira, o WhatsApp Web abre visível para escanear o QR Code (veja [WHATSAPP_SESSION_SETUP.md](WHATSAPP_SESSION_SETUP.md) e [WHATSAPP_AUTOMATION.md](WHATSAPP_AUTOMATION.md)). A automação de conta pessoal pode violar os termos do WhatsApp e há risco de bloqueio do número.
- **Celular:** o PWA gera e lista os avisos, mas o envio é manual: o botão abre a conversa pelo link `wa.me` com a mensagem pronta.

### Configurações
- Antecedência do lembrete, intervalo do lote e modelos de mensagem com marcadores `{Nome}`, `{Valor}`, `{Descricao}`, `{Vencimento}`.
- Alterações não reescrevem mensagens já geradas.

## Execução

```powershell
dotnet build GestaoPagamentos.slnx
dotnet test GestaoPagamentos.Tests/GestaoPagamentos.Tests.csproj
dotnet run --project GestaoPagamentos.Wpf
```

### PWA (celular)

```powershell
# no PC, em http://localhost:5133
dotnet run --project GestaoPagamentos.Pwa --launch-profile http

# acessível pelo celular na mesma rede Wi-Fi (troque pelo IP do PC; libere a porta no firewall)
dotnet run --project GestaoPagamentos.Pwa --no-launch-profile --urls http://0.0.0.0:5134 -- --environment Development
```

Preencha `Supabase:Url` e `Supabase:AnonKey` em `GestaoPagamentos.Pwa/wwwroot/appsettings.json` antes de entrar. O iPhone só instala o PWA ("Adicionar à Tela de Início") por HTTPS.

#### Publicação (Cloudflare Pages)

O PWA está publicado em **https://gestaoemprestimos.pages.dev** (projeto `gestaoemprestimos`, envio direto de arquivos; o nome não pode ser trocado depois). No iPhone, abra o endereço no Safari, entre com e-mail e senha e use Compartilhar > "Adicionar à Tela de Início".

O `appsettings.json` do repositório fica **vazio** de propósito. A URL e a chave publicável do Supabase são colocadas só na pasta publicada, antes do deploy, porque editar o arquivo depois de publicar quebra a verificação de integridade do service worker. Para publicar uma nova versão:

1. Publique em Release para uma pasta fora do repositório e preencha `Supabase:Url` e `Supabase:AnonKey` no `appsettings.json` dessa pasta (use a chave publicável, nunca a `service_role`):

   ```powershell
   dotnet publish GestaoPagamentos.Pwa -c Release -o C:\Projetos\publicacao-pwa\saida
   ```

2. Use a pasta `saida/wwwroot` como `site`, apague os arquivos `.br` e `.gz` e crie nela o arquivo `_redirects` com `/* /index.html 200` (faz os endereços diretos, como `/dividas`, não darem 404).
3. Envie a pasta:

   ```powershell
   npx wrangler login   # só na primeira vez
   npx wrangler pages deploy C:\Projetos\publicacao-pwa\site --project-name gestaoemprestimos --branch master
   ```

Não coloque a pasta publicada no repositório. O `.wrangler/` que o comando cria é só cache local.

### Testes contra o Supabase real

`db/tools/rodar-testes-supabase.ps1` roda os testes dos serviços no Supabase de verdade, com uma conta de teste cujo e-mail começa com `teste@`. **Cada teste apaga todos os dados dessa conta**; nunca use a conta de uso real. A senha é pedida na hora e não é gravada.

## Limitações
- Sem edição de valores/vencimentos após criação, descontos ou taxas individuais.
- Sem modo offline: com o Supabase, os dois apps precisam de internet. No modo SQLite não há sincronização entre máquinas; para backup, feche o app e copie a pasta de dados.
- Pagamentos dependem de confirmação manual; no celular o envio do WhatsApp também é manual. O envio automático só acontece no desktop, com o PC ligado.

> Este documento descreve o software e não substitui o contrato com o devedor nem avaliação jurídica das cobranças.
