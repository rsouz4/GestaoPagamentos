using GestaoPagamentos.Application.Common;
using GestaoPagamentos.Application.Configuracoes;
using GestaoPagamentos.Application.Persistence;
using GestaoPagamentos.Domain.Common;
using GestaoPagamentos.Domain.Dividas;
using GestaoPagamentos.Domain.Notificacoes;
using Microsoft.Extensions.Logging;

namespace GestaoPagamentos.Application.Notificacoes;

public sealed class NotificacaoService(
    IUnitOfWorkFactory uowFactory,
    ILauncher launcher,
    ILogger<EnviarMensagemWhatsAppHandler> logger,
    IClock clock)
{
    private readonly ILogger _logger = logger;

    /// <summary>
    /// O aviso de atraso só é gerado (e enviado) a partir deste número de dias depois do vencimento.
    /// No dia do vencimento sai o aviso de Vencimento; no dia seguinte não sai nada, para dar um dia de folga.
    /// A parcela continua contando como atrasada (e com multa) desde o dia seguinte ao vencimento.
    /// </summary>
    public const int DiasDeAtrasoParaAviso = 2;

    public async Task<IReadOnlyList<NotificacaoDto>> ListarAsync(
        StatusNotificacao? status = null,
        TipoNotificacao? tipo = null,
        CancellationToken ct = default)
    {
        await using var uow = await uowFactory.CriarAsync(ct);

        var lista = (await uow.Notificacoes.ListarAsync(status, tipo, ct))
            .OrderByDescending(n => n.DataGeracao)
            .ToList();

        if (lista.Count == 0)
            return [];

        var devedorIds = lista
            .Select(n => n.DevedorId)
            .Distinct()
            .ToList();

        var devedores = await uow.Devedores.ObterPorIdsAsync(devedorIds, ct);

        var parcelaIds = lista
            .Where(n => n.ParcelaId.HasValue)
            .Select(n => n.ParcelaId!.Value)
            .Distinct()
            .ToList();

        var parcelas = parcelaIds.Count == 0
            ? []
            : (await uow.Dividas.ListarPorParcelasAsync(parcelaIds, ct))
                .SelectMany(d => d.Parcelas.Select(p => (Divida: d, Parcela: p)))
                .ToDictionary(x => x.Parcela.Id);

        var hoje = clock.Hoje;

        return lista.Select(n =>
        {
            devedores.TryGetValue(n.DevedorId, out var devedor);
            (Divida Divida, Parcela Parcela)? info =
                n.ParcelaId.HasValue && parcelas.TryGetValue(n.ParcelaId.Value, out var x) ? x : null;

            return new NotificacaoDto(
                n.Id,
                n.DevedorId,
                devedor?.Nome ?? "-",
                devedor?.Telefone,
                n.Tipo,
                n.Status,
                n.Mensagem,
                info?.Divida.Descricao,
                info?.Parcela.Numero,
                info?.Parcela.ValorRestanteEm(hoje),
                info?.Parcela.DataVencimento,
                n.DataGeracao,
                n.DataEnvio);
        }).ToList();
    }

    public async Task<int> ContarPendentesAsync(CancellationToken ct = default)
    {
        await using var uow = await uowFactory.CriarAsync(ct);
        return await uow.Notificacoes.ContarPendentesAsync(ct);
    }

    public async Task<int> GerarAsync(CancellationToken ct = default)
    {
        await using var uow = await uowFactory.CriarAsync(ct);

        var config = await ConfiguracaoService.ObterOuCriarAsync(uow, ct);
        var hoje = clock.Hoje;
        var limiteLembrete = hoje.AddDays(config.DiasAntecedenciaLembrete);

        var ativas = await uow.Dividas.ListarAsync(StatusDivida.Ativa, null, ct);
        var devedorIds = ativas.Select(d => d.DevedorId).Distinct().ToList();
        var devedores = await uow.Devedores.ObterPorIdsAsync(devedorIds, ct);

        var atrasadasIds = ativas
            .SelectMany(d => d.Parcelas)
            .Where(p => !p.EstaQuitada && p.DataVencimento <= hoje)
            .Select(p => p.Id)
            .ToList();

        if (atrasadasIds.Count > 0)
        {
            var lembretesPendentes = await uow.Notificacoes.ListarPendentesPorParcelasAsync(
                atrasadasIds, TipoNotificacao.Lembrete, ct);
            foreach (var n in lembretesPendentes) n.Descartar();
        }

        var existentes = (await uow.Notificacoes.ListarChavesExistentesAsync(ct)).ToHashSet();

        var geradas = 0;
        foreach (var divida in ativas)
        {
            if (!devedores.TryGetValue(divida.DevedorId, out var devedor)) continue;

            foreach (var parcela in divida.Parcelas.Where(p => !p.EstaQuitada))
            {
                TipoNotificacao? tipo = null;
                if (parcela.DataVencimento.AddDays(DiasDeAtrasoParaAviso) <= hoje) tipo = TipoNotificacao.Atraso;
                else if (parcela.DataVencimento == hoje) tipo = TipoNotificacao.Vencimento;
                else if (parcela.DataVencimento > hoje && parcela.DataVencimento <= limiteLembrete) tipo = TipoNotificacao.Lembrete;

                if (tipo is null) continue;
                if (!existentes.Add((parcela.Id, tipo.Value))) continue;

                var template = tipo == TipoNotificacao.Atraso ? config.TemplateAtraso : config.TemplateLembrete;
                var mensagem = WhatsAppLinkBuilder.RenderizarTemplate(
                    template, devedor.Nome, parcela.ValorRestanteEm(hoje), parcela.DataVencimento, divida.Descricao);

                await uow.Notificacoes.AdicionarAsync(
                    Notificacao.Criar(devedor.Id, parcela.Id, tipo.Value, mensagem, clock.Agora), ct);
                geradas++;
            }
        }

        await uow.SalvarAsync(ct);
        return geradas;
    }

    public async Task<Result> EnviarAsync(Guid notificacaoId, string? mensagemEditada = null, CancellationToken ct = default)
    {
        try
        {
            await using var uow = await uowFactory.CriarAsync(ct);

            var notificacao = await uow.Notificacoes.ObterAsync(notificacaoId, ct);
            if (notificacao is null) return Result.Falha("Notificação não encontrada.");
            if (notificacao.Status != StatusNotificacao.Pendente) return Result.Falha("A notificação não está pendente.");

            var devedor = await uow.Devedores.ObterAsync(notificacao.DevedorId, ct);
            if (devedor is null) return Result.Falha("Devedor não encontrado.");

            if (!string.IsNullOrWhiteSpace(mensagemEditada) && mensagemEditada.Trim() != notificacao.Mensagem)
                notificacao.AtualizarMensagem(mensagemEditada);

            var link = WhatsAppLinkBuilder.MontarLink(devedor.Telefone, notificacao.Mensagem);
            if (link is null) return Result.Falha($"Telefone inválido ou ausente para {devedor.Nome}.");

            launcher.Abrir(link);
            notificacao.MarcarComoEnviada(clock.Agora);
            await uow.SalvarAsync(ct);
            return Result.Ok();
        }
        catch (DomainException ex)
        {
            return Result.Falha(ex.Message);
        }
    }

    public async Task<Result> IgnorarAsync(Guid notificacaoId, CancellationToken ct = default)
    {
        await using var uow = await uowFactory.CriarAsync(ct);

        var notificacao = await uow.Notificacoes.ObterAsync(notificacaoId, ct);
        if (notificacao is null) return Result.Falha("Notificação não encontrada.");

        notificacao.Ignorar();
        await uow.SalvarAsync(ct);
        return Result.Ok();
    }

    public Task<IReadOnlyList<NotificacaoDto>> PrepararLoteAtrasadosAsync(CancellationToken ct = default) =>
        ListarAsync(StatusNotificacao.Pendente, TipoNotificacao.Atraso, ct);

    public async Task<LoteResultado> EnviarLoteAsync(
        IReadOnlyList<NotificacaoDto> itens,
        IProgress<LoteProgresso>? progresso = null,
        CancellationToken ct = default)
    {
        int intervalo;
        await using (var uow = await uowFactory.CriarAsync(ct))
            intervalo = (await ConfiguracaoService.ObterOuCriarAsync(uow, ct)).IntervaloEnvioLoteMs;

        var enviadas = 0;
        var puladas = 0;

        for (var i = 0; i < itens.Count; i++)
        {
            if (ct.IsCancellationRequested) return new LoteResultado(enviadas, puladas, true);

            var item = itens[i];
            progresso?.Report(new LoteProgresso(i + 1, itens.Count, item.DevedorNome));

            var resultado = await EnviarAsync(item.Id, null, CancellationToken.None);
            if (resultado.Sucesso) enviadas++;
            else puladas++;

            if (i < itens.Count - 1 && intervalo > 0)
            {
                try
                {
                    await Task.Delay(intervalo, ct);
                }
                catch (OperationCanceledException)
                {
                    return new LoteResultado(enviadas, puladas, true);
                }
            }
        }

        return new LoteResultado(enviadas, puladas, false);
    }

    /// <summary>
    /// Gera os avisos do dia e envia, pelo WhatsApp Web, os pendentes de Atraso e Vencimento, esperando
    /// <paramref name="intervaloEntreEnvios"/> entre eles. Antes de enviar, confirma que o WhatsApp Web está
    /// logado; se não estiver, para sem tentar nenhum aviso (todos continuam pendentes).
    /// </summary>
    /// <param name="aoIniciar">Chamado com a quantidade de avisos, depois de confirmado o login e antes do primeiro envio.</param>
    public async Task<AutoEnvioResultado> EnviarPendentesViaWhatsAppWebAsync(
        IWhatsAppAutomationService automationService,
        TimeSpan intervaloEntreEnvios,
        Func<int, Task>? aoIniciar = null,
        CancellationToken ct = default)
    {
        await GerarAsync(ct);

        var pendentes = (await ListarAsync(StatusNotificacao.Pendente, null, ct))
            .Where(n => n.Tipo is TipoNotificacao.Atraso or TipoNotificacao.Vencimento)
            .ToList();

        if (pendentes.Count == 0)
            return new AutoEnvioResultado(0, 0, 0, false, false);

        if (!await automationService.VerificarAutenticacaoAsync(ct))
        {
            _logger.LogWarning(
                "WhatsApp Web não autenticado: {Quantidade} aviso(s) continuam pendentes e serão tentados na próxima abertura",
                pendentes.Count);
            return new AutoEnvioResultado(pendentes.Count, 0, 0, true, false);
        }

        if (aoIniciar is not null)
            await aoIniciar(pendentes.Count);

        var enviadas = 0;
        var falhadas = 0;

        for (var i = 0; i < pendentes.Count; i++)
        {
            if (ct.IsCancellationRequested)
                return new AutoEnvioResultado(pendentes.Count, enviadas, falhadas, false, true);

            var aviso = pendentes[i];
            try
            {
                _logger.LogInformation("Enviando notificação {Numero}/{Total} para {Devedor}", i + 1, pendentes.Count, aviso.DevedorNome);

                if (await EnviarViaWhatsAppWebAsync(aviso.Id, automationService, ct)) enviadas++;
                else
                {
                    falhadas++;
                    _logger.LogWarning("Falha ao enviar notificação para {Devedor}", aviso.DevedorNome);
                }
            }
            catch (OperationCanceledException)
            {
                return new AutoEnvioResultado(pendentes.Count, enviadas, falhadas, false, true);
            }
            catch (Exception ex)
            {
                falhadas++;
                _logger.LogError(ex, "Exceção ao enviar notificação para {Devedor}", aviso.DevedorNome);
            }

            // Intervalo entre envios para evitar bloqueio do WhatsApp
            if (i < pendentes.Count - 1 && intervaloEntreEnvios > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(intervaloEntreEnvios, ct);
                }
                catch (OperationCanceledException)
                {
                    return new AutoEnvioResultado(pendentes.Count, enviadas, falhadas, false, true);
                }
            }
        }

        return new AutoEnvioResultado(pendentes.Count, enviadas, falhadas, false, false);
    }

    public async Task<bool> EnviarViaWhatsAppWebAsync(Guid notificacaoId, IWhatsAppAutomationService automationService, CancellationToken ct = default)
    {
        await using var uow = await uowFactory.CriarAsync(ct);

        var notificacao = await uow.Notificacoes.ObterAsync(notificacaoId, ct);
        if (notificacao is null)
        {
            throw new InvalidOperationException("Notificação não encontrada.");
        }

        var devedor = await uow.Devedores.ObterAsync(notificacao.DevedorId, ct);
        if (devedor is null)
        {
            throw new InvalidOperationException("Devedor não encontrado.");
        }

        if (!WhatsAppLinkBuilder.TelefoneValido(devedor.Telefone))
        {
            throw new InvalidOperationException($"Telefone inválido para o devedor {devedor.Nome}");
        }

        var telefoneNormalizado = WhatsAppLinkBuilder.NormalizarTelefone(devedor.Telefone)!;

        // Executa comando de envio via automação
        var handler = new EnviarMensagemWhatsAppHandler(automationService, logger);

        var command = new EnviarMensagemWhatsAppCommand(
            notificacaoId,
            telefoneNormalizado,
            notificacao.Mensagem);

        var result = await handler.Handle(command, ct);

        if (result.Sucesso)
        {
            // Marca notificação como enviada
            notificacao.MarcarComoEnviada(clock.Agora);
            await uow.SalvarAsync(ct);
            return true;
        }

        return false;
    }
}
