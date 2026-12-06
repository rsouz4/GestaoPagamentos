using System.Globalization;
using GestaoPagamentos.Domain.Dividas;
using GestaoPagamentos.Domain.Notificacoes;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>Valores, datas e rótulos em português do Brasil, em um só lugar.</summary>
public static class Formato
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public static string Moeda(decimal valor) => valor.ToString("C2", PtBr);
    public static string Data(DateOnly data) => data.ToString("dd/MM/yyyy", PtBr);
    public static string DataHora(DateTime data) => data.ToString("dd/MM/yyyy HH:mm", PtBr);

    /// <summary>0,30 vira "30%"; 0,125 vira "12,5%".</summary>
    public static string Percentual(decimal fracao) => (fracao * 100m).ToString("0.##", PtBr) + "%";

    public static string Status(StatusParcela s) => s switch
    {
        StatusParcela.Pendente => "Pendente",
        StatusParcela.PagaParcial => "Paga em parte",
        StatusParcela.Paga => "Paga",
        StatusParcela.Atrasada => "Atrasada",
        _ => s.ToString()
    };

    public static string Status(StatusDivida s) => s switch
    {
        StatusDivida.Ativa => "Ativa",
        StatusDivida.Quitada => "Quitada",
        StatusDivida.Cancelada => "Cancelada",
        _ => s.ToString()
    };

    public static string Tipo(TipoDivida t) => t == TipoDivida.Parcelada ? "Parcelada" : "Avulsa";

    public static string Tipo(TipoNotificacao t) => t switch
    {
        TipoNotificacao.Lembrete => "Lembrete",
        TipoNotificacao.Atraso => "Atraso",
        TipoNotificacao.Vencimento => "Vencimento",
        TipoNotificacao.PagamentoRecebido => "Pagamento",
        _ => t.ToString()
    };

    /// <summary>Classe de cor da etiqueta de status (definida em gestao.css).</summary>
    public static string Classe(StatusParcela s) => s switch
    {
        StatusParcela.Paga => "ok",
        StatusParcela.Atrasada => "perigo",
        StatusParcela.PagaParcial => "aviso",
        _ => "neutro"
    };

    public static string Classe(StatusDivida s) => s switch
    {
        StatusDivida.Quitada => "ok",
        StatusDivida.Cancelada => "perigo",
        _ => "neutro"
    };
}
