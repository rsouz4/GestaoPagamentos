using System.Text.Json;
using System.Text.Json.Nodes;
using GestaoPagamentos.Nuvem;

namespace GestaoPagamentos.Pwa.Servicos;

/// <summary>
/// Passa tudo para a API do Supabase e, depois de qualquer gravação (função do banco ou exclusão), limpa o
/// <see cref="CacheDeTelas"/>: assim nenhuma tela mostra um valor anterior a uma mudança feita neste aparelho.
/// </summary>
public sealed class ApiQueLimpaCache(IApiSupabase api, CacheDeTelas cache) : IApiSupabase
{
    public Task<IReadOnlyList<JsonElement>> ListarAsync(string caminho, CancellationToken ct = default) =>
        api.ListarAsync(caminho, ct);

    public Task<long> ContarAsync(string caminho, CancellationToken ct = default) =>
        api.ContarAsync(caminho, ct);

    public async Task ChamarFuncaoAsync(string funcao, JsonObject parametros, CancellationToken ct = default)
    {
        try
        {
            await api.ChamarFuncaoAsync(funcao, parametros, ct);
        }
        finally
        {
            // Mesmo se falhar: a resposta pode ter se perdido depois de o banco gravar.
            cache.Limpar();
        }
    }

    public async Task ExcluirAsync(string caminhoComFiltro, CancellationToken ct = default)
    {
        try
        {
            await api.ExcluirAsync(caminhoComFiltro, ct);
        }
        finally
        {
            cache.Limpar();
        }
    }
}
