using Microsoft.AspNetCore.Components;

namespace GestaoPagamentos.Pwa.Componentes;

/// <summary>Base das telas: uma ação por vez, com erro mostrado na tela em vez de derrubar o app.</summary>
public abstract class PaginaBase : ComponentBase
{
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
}
