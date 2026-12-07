using GestaoPagamentos.Application.Autenticacao;
using GestaoPagamentos.Application.Common;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>
/// Estado de login visto pela interface. Na abertura tenta reaproveitar a sessão guardada no navegador;
/// sem ela, o app mostra a tela de login.
/// </summary>
public sealed class SessaoUsuario(IAuthService auth, CacheDeTelas cache)
{
    public enum Situacao { Verificando, Deslogada, Logada }

    private Task? _inicio;

    public Situacao Estado { get; private set; } = Situacao.Verificando;
    public string? Email => auth.EmailAtual;
    public event Action? Mudou;

    /// <summary>Verifica a sessão guardada uma única vez, mesmo que vários componentes peçam.</summary>
    public Task IniciarAsync() => _inicio ??= VerificarAsync();

    private async Task VerificarAsync()
    {
        Estado = await auth.RestaurarSessaoAsync() ? Situacao.Logada : Situacao.Deslogada;
        Mudou?.Invoke();
    }

    public async Task<Result> EntrarAsync(string email, string senha, bool manterConectado)
    {
        var resultado = await auth.EntrarAsync(email, senha, manterConectado);
        if (resultado.Sucesso)
        {
            cache.Limpar(); // dados de outra conta nunca aparecem para esta
            Estado = Situacao.Logada;
            Mudou?.Invoke();
        }

        return resultado;
    }

    public async Task SairAsync()
    {
        await auth.SairAsync();
        cache.Limpar();
        Estado = Situacao.Deslogada;
        Mudou?.Invoke();
    }
}
