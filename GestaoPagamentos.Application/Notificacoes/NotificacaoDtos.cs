using GestaoPagamentos.Domain.Notificacoes;

namespace GestaoPagamentos.Application.Notificacoes;

public sealed record NotificacaoDto(
    Guid Id,
    Guid DevedorId,
    string DevedorNome,
    string? Telefone,
    TipoNotificacao Tipo,
    StatusNotificacao Status,
    string Mensagem,
    string? Descricao,
    int? NumeroParcela,
    decimal? Valor,
    DateOnly? Vencimento,
    DateTime DataGeracao,
    DateTime? DataEnvio);

public sealed record LoteProgresso(int Atual, int Total, string DevedorNome);

public sealed record LoteResultado(int Enviadas, int Puladas, bool Cancelado);

/// <summary>
/// Resultado do envio automático pelo WhatsApp Web. <paramref name="NaoAutenticado"/> indica que nada foi enviado
/// porque o WhatsApp Web não estava logado; os avisos continuam pendentes para a próxima vez.
/// </summary>
public sealed record AutoEnvioResultado(int Total, int Enviadas, int Falhadas, bool NaoAutenticado, bool Cancelado);
