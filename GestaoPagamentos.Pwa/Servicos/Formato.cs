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

    /// <summary>Dia do mês com dois dígitos ("06"), para o calendário das parcelas.</summary>
    public static string Dia(DateOnly data) => data.Day.ToString("00", PtBr);

    /// <summary>Mês abreviado em maiúsculas ("DEZ").</summary>
    public static string Mes(DateOnly data) => data.ToString("MMM", PtBr).TrimEnd('.').ToUpperInvariant();

    /// <summary>Situação de uma data de vencimento em relação a hoje, com a cor sugerida.</summary>
    public readonly record struct Prazo(string Texto, string Classe);

    public static Prazo PrazoDe(DateOnly vencimento, DateOnly hoje)
    {
        var dias = vencimento.DayNumber - hoje.DayNumber;
        return dias switch
        {
            < 0 => new Prazo($"{-dias} {(dias == -1 ? "dia" : "dias")} de atraso", "perigo"),
            0 => new Prazo("Vence hoje", "aviso"),
            1 => new Prazo("Vence amanhã", "aviso"),
            <= 3 => new Prazo($"Vence em {dias} dias", "aviso"),
            _ => new Prazo($"Vence em {dias} dias", "neutro")
        };
    }

    /// <summary>Quanto já foi pago, de 0 a 100, para a barra de progresso.</summary>
    public static int Porcentagem(decimal parte, decimal total) =>
        total <= 0m ? 0 : (int)Math.Clamp(Math.Round(parte / total * 100m, MidpointRounding.AwayFromZero), 0m, 100m);

    /// <summary>"11950875456" vira "(11) 95087-5456"; formatos desconhecidos ficam como foram digitados.</summary>
    public static string Telefone(string? telefone)
    {
        if (string.IsNullOrWhiteSpace(telefone)) return string.Empty;

        var d = new string(telefone.Where(char.IsDigit).ToArray());
        if (d.StartsWith("55", StringComparison.Ordinal) && d.Length is 12 or 13) d = d[2..];

        return d.Length switch
        {
            11 => $"({d[..2]}) {d[2..7]}-{d[7..]}",
            10 => $"({d[..2]}) {d[2..6]}-{d[6..]}",
            _ => telefone.Trim()
        };
    }

    /// <summary>Até duas letras para o círculo do devedor: primeira do primeiro nome e da última palavra.</summary>
    public static string Iniciais(string? nome)
    {
        var partes = (nome ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return partes.Length switch
        {
            0 => "?",
            1 => partes[0][..1].ToUpperInvariant(),
            _ => (partes[0][..1] + partes[^1][..1]).ToUpperInvariant()
        };
    }

    /// <summary>Cor do círculo do devedor: sempre a mesma para o mesmo nome (matiz de 0 a 359).</summary>
    public static int Matiz(string? nome)
    {
        uint hash = 17;
        foreach (var c in (nome ?? string.Empty).ToUpperInvariant()) hash = unchecked(hash * 31 + c);
        return (int)(hash % 360);
    }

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
