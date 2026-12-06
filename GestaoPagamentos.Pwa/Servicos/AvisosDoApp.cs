using GestaoPagamentos.Application.Notificacoes;
using Microsoft.JSInterop;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>Mensagens rápidas na tela e aviso de que as notificações mudaram (para atualizar o selo da aba).</summary>
public sealed class AvisosDoApp
{
    public event Action<string>? Toast;
    public event Action? NotificacoesAlteradas;

    public void Mostrar(string mensagem) => Toast?.Invoke(mensagem);
    public void NotificarNotificacoesAlteradas() => NotificacoesAlteradas?.Invoke();
}

/// <summary>Caixa de confirmação do próprio navegador, para ações que não têm volta.</summary>
public sealed class Confirmador(IJSRuntime js)
{
    public async Task<bool> ConfirmarAsync(string mensagem) => await js.InvokeAsync<bool>("confirm", mensagem);
}

/// <summary>
/// O WhatsApp é aberto por um link comum (wa.me), que o Safari sempre aceita por vir direto de um toque.
/// Por isso o serviço de notificações não precisa abrir nada sozinho: só marca a notificação como enviada.
/// </summary>
public sealed class LauncherSemAcao : ILauncher
{
    public void Abrir(string url)
    {
    }
}
