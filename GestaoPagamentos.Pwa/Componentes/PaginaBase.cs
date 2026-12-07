using GestaoPagamentos.Pwa.Servicos;
using Microsoft.AspNetCore.Components;

namespace GestaoPagamentos.Pwa.Componentes;

/// <summary>Base das telas: uma ação por vez, com erro mostrado na tela em vez de derrubar o app.</summary>
public abstract class PaginaBase : ComponentBase
{
    [Inject] private CacheDeTelas Cache { get; set; } = default!;
    [Inject] private AvisosDoApp AvisosDaBase { get; set; } = default!;

    protected bool Ocupado { get; private set; }
    protected string? Erro { get; set; }

    protected async Task ExecutarAsync(Func<Task> acao)
    {
        if (Ocupado) return;

        Ocupado = true;
        Erro = null;
        StateHasChanged();
        try
        {
            await acao();
        }
        catch (Exception ex)
        {
            Erro = ex.Message;
        }
        finally
        {
            Ocupado = false;
            StateHasChanged();
        }
    }

    /// <summary>
    /// Mostra na hora o que a tela tinha da última vez (se tiver) e busca de novo no banco. O resultado novo
    /// só é aplicado se for diferente do guardado. Se a busca falhar e havia dados guardados, eles continuam
    /// na tela e só aparece um aviso.
    /// </summary>
    protected async Task CarregarComCacheAsync<T>(string chave, Func<Task<T>> buscar, Action<T> aplicar) where T : notnull
    {
        var temGuardado = Cache.TentarObter<T>(chave, out var guardado);
        if (temGuardado) aplicar(guardado!);

        await ExecutarAsync(async () =>
        {
            try
            {
                var novo = await buscar();
                if (Cache.Guardar(chave, novo)) aplicar(novo);
            }
            catch (Exception ex) when (temGuardado)
            {
                AvisosDaBase.Mostrar($"Não foi possível atualizar ({ex.Message}). Mostrando os últimos dados.");
            }
        });
    }

    /// <summary>Busca no banco e guarda no cache, sem comparar: para depois de uma gravação feita na própria tela.</summary>
    protected async Task<T> BuscarEGuardarAsync<T>(string chave, Func<Task<T>> buscar) where T : notnull
    {
        var novo = await buscar();
        Cache.Guardar(chave, novo);
        return novo;
    }
}
