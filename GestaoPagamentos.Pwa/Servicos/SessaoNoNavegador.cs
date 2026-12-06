using GestaoPagamentos.Application.Autenticacao;
using Microsoft.JSInterop;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>
/// Guarda a sessão do usuário no armazenamento local do navegador (o equivalente ao arquivo protegido
/// pelo Windows no WPF). É o mesmo lugar onde a biblioteca oficial do Supabase para JavaScript guarda a sessão.
///
/// Usa a chamada <b>síncrona</b> ao JavaScript de propósito: o cliente do Supabase pede a sessão de forma
/// síncrona, e esperar uma chamada assíncrona travaria o app inteiro, porque o WebAssembly roda em uma só thread.
/// </summary>
public sealed class SessaoNoNavegador(IJSRuntime js) : ISessionStore
{
    private const string Chave = "gestao-pagamentos.sessao.v1";

    private IJSInProcessRuntime Js => (IJSInProcessRuntime)js;

    public Task<string?> LerAsync(CancellationToken ct = default) =>
        Task.FromResult(Js.Invoke<string?>("localStorage.getItem", Chave));

    public Task GravarAsync(string conteudo, CancellationToken ct = default)
    {
        Js.InvokeVoid("localStorage.setItem", Chave, conteudo);
        return Task.CompletedTask;
    }

    public Task ApagarAsync(CancellationToken ct = default)
    {
        Js.InvokeVoid("localStorage.removeItem", Chave);
        return Task.CompletedTask;
    }
}
