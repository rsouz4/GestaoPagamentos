using System.Globalization;
using GestaoPagamentos.Application.Autenticacao;
using GestaoPagamentos.Application.Common;
using GestaoPagamentos.Application.Configuracoes;
using GestaoPagamentos.Application.Devedores;
using GestaoPagamentos.Application.Dividas;
using GestaoPagamentos.Application.Notificacoes;
using GestaoPagamentos.Application.Pagamentos;
using GestaoPagamentos.Application.Relatorios;
using GestaoPagamentos.Nuvem;
using GestaoPagamentos.Pwa;
using GestaoPagamentos.Pwa.Servicos;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

// O app inteiro é em português do Brasil: R$ 1.300,00 e 25/11/2026.
var cultura = new CultureInfo("pt-BR");
CultureInfo.DefaultThreadCurrentCulture = cultura;
CultureInfo.DefaultThreadCurrentUICulture = cultura;
CultureInfo.CurrentCulture = cultura;
CultureInfo.CurrentUICulture = cultura;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// URL e chave pública (publishable/anon) do projeto Supabase, em wwwroot/appsettings*.json.
// A chave é pública por desenho: quem protege os dados é o login junto com o RLS do banco.
var supabase = builder.Configuration.GetSection("Supabase").Get<SupabaseConfig>() ?? new SupabaseConfig();

builder.Services.AddSupabaseAutenticacao(supabase);
builder.Services.AddSupabaseArmazenamento();

// Cache das telas: a API passa por um envoltório que limpa o cache a cada gravação.
builder.Services.AddSingleton<CacheDeTelas>();
var apiOriginal = builder.Services.Last(d => d.ServiceType == typeof(IApiSupabase));
builder.Services.Remove(apiOriginal);
builder.Services.AddSingleton<IApiSupabase>(provedor => new ApiQueLimpaCache(
    (IApiSupabase)apiOriginal.ImplementationFactory!(provedor),
    provedor.GetRequiredService<CacheDeTelas>()));
builder.Services.AddSingleton<ISessionStore, SessaoNoNavegador>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<ILauncher, LauncherSemAcao>();
builder.Services.AddSingleton<AvisosDoApp>();
builder.Services.AddSingleton<Confirmador>();

builder.Services.AddSingleton<DevedorService>();
builder.Services.AddSingleton<DividaService>();
builder.Services.AddSingleton<PagamentoService>();
builder.Services.AddSingleton<NotificacaoService>();
builder.Services.AddSingleton<ConfiguracaoService>();
builder.Services.AddSingleton<RelatorioService>();

builder.Services.AddSingleton(supabase);
builder.Services.AddSingleton<SessaoUsuario>();

await builder.Build().RunAsync();
