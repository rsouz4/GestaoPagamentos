using GestaoPagamentos.Application.Notificacoes;
using Microsoft.JSInterop;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>
/// Abre um endereço (por exemplo, o link wa.me do WhatsApp) em outra aba.
/// Provisório: no iPhone, abrir depois de uma espera assíncrona pode ser bloqueado por não vir direto de um toque;
/// a tela de notificações (etapa 5.3) vai usar um link comum, que o Safari sempre aceita.
/// </summary>
public sealed class AbridorDeLinks(IJSRuntime js) : ILauncher
{
    public void Abrir(string url) => ((IJSInProcessRuntime)js).InvokeVoid("open", url, "_blank");
}
