using System.Globalization;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>Leitura dos campos digitados, no mesmo formato aceito pelo WPF (1.300,50 ou R$ 1.300,50).</summary>
public static class Entrada
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public static bool TentarDecimal(string? texto, out decimal valor) =>
        decimal.TryParse(texto, NumberStyles.Currency, PtBr, out valor);

    public static string? NuloSeVazio(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
