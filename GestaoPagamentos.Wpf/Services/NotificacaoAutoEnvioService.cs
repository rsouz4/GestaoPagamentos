using GestaoPagamentos.Application.Notificacoes;
using GestaoPagamentos.Infrastructure.Notificacoes;
using GestaoPagamentos.Wpf.Common;
using GestaoPagamentos.Wpf.Shell;
using Microsoft.Extensions.Logging;

namespace GestaoPagamentos.Wpf.Services;

public sealed class NotificacaoAutoEnvioService(
    NotificacaoService notificacaoService,
    IWhatsAppAutomationService automationService,
    AppEvents appEvents,
    IDialogService dialogs,
    PlaywrightWhatsAppConfig whatsAppConfig,
    ILogger<NotificacaoAutoEnvioService> logger)
{
    /// <summary>Quanto tempo cada toast fica na tela (o da janela principal fecha em 5 s).</summary>
    private static readonly TimeSpan TempoDoToast = TimeSpan.FromSeconds(5);

    private const string MensagemSessaoNaoAberta =
        "Não foi possível abrir a página do WhatsApp Web. " +
        "Abra e feche o aplicativo para autenticar o número do WhatsApp.";

    private static readonly SemaphoreSlim _semaphore = new(1, 1);
    private bool _executando;

    /// <summary>
    /// Ao iniciar a aplicação, envia pelo WhatsApp Web os avisos pendentes de atraso e de vencimento.
    /// Se o WhatsApp Web não estiver logado, não tenta nenhum aviso: eles ficam pendentes para a próxima abertura.
    /// </summary>
    public async Task ExecutarEnvioAutomaticoAoIniciarAsync(CancellationToken ct = default)
    {
        // Evita múltiplas execuções simultâneas
        if (_executando)
        {
            logger.LogWarning("Auto-envio já em execução, ignorando nova chamada");
            return;
        }

        if (!await _semaphore.WaitAsync(0))
        {
            logger.LogWarning("Aguardando conclusão do auto-envio anterior...");
            return;
        }

        try
        {
            _executando = true;
            logger.LogInformation("Iniciando auto-envio de notificações ao startup");

            var resultado = await notificacaoService.EnviarPendentesViaWhatsAppWebAsync(
                automationService,
                whatsAppConfig.IntervaloEntreEnvios,
                async quantidade =>
                {
                    appEvents.MostrarToast("✅ WhatsApp autenticado com sucesso");

                    // Um toast novo troca o anterior na hora; espera o de login terminar de aparecer.
                    await Task.Delay(TempoDoToast, ct);

                    logger.LogInformation("Iniciando envio automático de {Quantidade} notificação(ões)", quantidade);
                    appEvents.MostrarToast($"🤖 Enviando {quantidade} notificação(ões) automaticamente...");
                },
                ct);

            if (resultado.Total == 0)
            {
                logger.LogInformation("Nenhuma notificação pendente para enviar");
                return;
            }

            if (resultado.NaoAutenticado)
            {
                appEvents.MostrarToast($"⚠️ WhatsApp Web não está logado. {resultado.Total} aviso(s) continuam pendentes.");

                // O popup bloqueia até o OK, então vai para a thread da tela sem segurar o fim do auto-envio.
                _ = System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => dialogs.Aviso(MensagemSessaoNaoAberta, "WhatsApp Web"));
                return;
            }

            if (resultado.Cancelado)
            {
                logger.LogWarning("Auto-envio cancelado pelo usuário");
                appEvents.MostrarToast("❌ Auto-envio foi cancelado");
                return;
            }

            appEvents.MostrarToast(resultado.Falhadas == 0
                ? $"✅ Auto-envio concluído: {resultado.Enviadas} mensagem(ns) enviada(s)"
                : $"⚠️ Auto-envio concluído: {resultado.Enviadas} enviada(s), {resultado.Falhadas} falhada(s)");

            logger.LogInformation(
                "Auto-envio finalizado: {Enviadas} enviadas, {Falhadas} falhadas",
                resultado.Enviadas,
                resultado.Falhadas);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Auto-envio foi cancelado");
            appEvents.MostrarToast("❌ Auto-envio foi cancelado");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro fatal durante auto-envio de notificações");
            appEvents.MostrarToast("❌ Erro ao enviar notificações automaticamente");
        }
        finally
        {
            _executando = false;
            _semaphore.Release();
        }
    }
}
