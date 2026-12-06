using System.Globalization;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>Valores e datas no formato brasileiro, em um só lugar.</summary>
public static class Formato
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public static string Moeda(decimal valor) => valor.ToString("C2", PtBr);
    public static string Data(DateOnly data) => data.ToString("dd/MM/yyyy", PtBr);
}
