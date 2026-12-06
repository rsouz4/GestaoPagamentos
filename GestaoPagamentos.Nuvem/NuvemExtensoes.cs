using GestaoPagamentos.Application.Autenticacao;
using GestaoPagamentos.Application.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoPagamentos.Nuvem;

/// <summary>
/// Registro dos serviços da nuvem, para qualquer aplicação que use o Supabase (hoje o WPF; depois a PWA).
/// </summary>
public static class NuvemExtensoes
{
    /// <summary>
    /// Login por e-mail e senha pelo Supabase. Quem chama precisa registrar um
    /// <see cref="ISessionStore"/> (no WPF, um arquivo protegido pelo Windows; no navegador, o armazenamento local).
    /// </summary>
    public static IServiceCollection AddSupabaseAutenticacao(this IServiceCollection services, SupabaseConfig config)
    {
        services.AddSingleton(config);
        services.AddSingleton<SessaoPersistenteSupabase>();
        services.AddSingleton<ClienteSupabase>();
        services.AddSingleton<IAuthService, SupabaseAuthService>();
        return services;
    }

    /// <summary>
    /// Leitura e gravação dos dados no Supabase. Exige <see cref="AddSupabaseAutenticacao"/>, porque é o
    /// login que libera as linhas do usuário (RLS).
    /// </summary>
    public static IServiceCollection AddSupabaseArmazenamento(this IServiceCollection services, HttpClient? http = null)
    {
        services.AddSingleton<IApiSupabase>(provedor => new ApiSupabase(
            provedor.GetRequiredService<ClienteSupabase>(),
            provedor.GetRequiredService<SupabaseConfig>(),
            http ?? new HttpClient()));
        services.AddSingleton<IUnitOfWorkFactory, SupabaseUnitOfWorkFactory>();
        return services;
    }
}
