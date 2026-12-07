using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>
/// Guarda, só na memória do app, os dados que cada tela mostrou por último. Ao voltar a uma tela, ela
/// aparece na hora com esses dados enquanto a consulta nova roda; o resultado novo só é aplicado se for
/// diferente do guardado, para a tela não piscar à toa.
/// Nada vai para o armazenamento do aparelho: fechar o app, entrar ou sair da conta e qualquer gravação
/// limpam tudo (veja <see cref="ApiQueLimpaCache"/>).
/// </summary>
public sealed class CacheDeTelas
{
    private sealed record Item(object Valor, string? Assinatura);

    private readonly Dictionary<string, Item> _itens = [];

    public bool TentarObter<T>(string chave, [MaybeNullWhen(false)] out T valor)
    {
        if (_itens.TryGetValue(chave, out var item) && item.Valor is T guardado)
        {
            valor = guardado;
            return true;
        }

        valor = default;
        return false;
    }

    /// <summary>Guarda o valor e diz se ele mudou em relação ao que estava guardado (ou se não havia nada).</summary>
    public bool Guardar<T>(string chave, T valor) where T : notnull
    {
        var assinatura = Assinar(valor);
        var mudou = !_itens.TryGetValue(chave, out var anterior)
                    || assinatura is null
                    || anterior.Assinatura != assinatura;

        _itens[chave] = new Item(valor, assinatura);
        return mudou;
    }

    public void Limpar() => _itens.Clear();

    /// <summary>
    /// Compara pelo conteúdo serializado: os DTOs têm listas, e a igualdade dos records não olha dentro delas.
    /// Se não der para serializar, devolve null e o valor sempre conta como mudado (nunca esconde dado novo).
    /// </summary>
    private static string? Assinar<T>(T valor)
    {
        try
        {
            return JsonSerializer.Serialize(valor);
        }
        catch
        {
            return null;
        }
    }
}
