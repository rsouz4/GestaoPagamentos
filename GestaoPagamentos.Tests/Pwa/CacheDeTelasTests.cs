using System.Text.Json;
using System.Text.Json.Nodes;
using GestaoPagamentos.Nuvem;
using GestaoPagamentos.Pwa.Servicos;
using Moq;

namespace GestaoPagamentos.Tests.Pwa;

public class CacheDeTelasTests
{
    private sealed record Linha(string Nome, decimal Valor);
    private sealed record Dados(IReadOnlyList<Linha> Linhas);

    [Fact]
    public void Primeira_vez_conta_como_mudanca_e_fica_guardado()
    {
        var cache = new CacheDeTelas();

        Assert.False(cache.TentarObter<Dados>("x", out _));
        Assert.True(cache.Guardar("x", new Dados([new("Ana", 10m)])));
        Assert.True(cache.TentarObter<Dados>("x", out var guardado));
        Assert.Equal("Ana", guardado.Linhas[0].Nome);
    }

    [Fact]
    public void Mesmo_conteudo_em_outra_lista_nao_conta_como_mudanca()
    {
        var cache = new CacheDeTelas();
        cache.Guardar("x", new Dados([new("Ana", 10m)]));

        // Listas diferentes com o mesmo conteúdo: a tela não deve redesenhar.
        Assert.False(cache.Guardar("x", new Dados([new("Ana", 10m)])));
    }

    [Fact]
    public void Conteudo_diferente_conta_como_mudanca()
    {
        var cache = new CacheDeTelas();
        cache.Guardar("x", new Dados([new("Ana", 10m)]));

        Assert.True(cache.Guardar("x", new Dados([new("Ana", 12m)])));
        Assert.True(cache.Guardar("x", new Dados([new("Ana", 12m), new("Bia", 5m)])));
    }

    [Fact]
    public void Chaves_sao_independentes_e_limpar_apaga_todas()
    {
        var cache = new CacheDeTelas();
        cache.Guardar("a", new Dados([]));
        cache.Guardar("b", new Dados([]));

        Assert.True(cache.Guardar("c", new Dados([])));

        cache.Limpar();

        Assert.False(cache.TentarObter<Dados>("a", out _));
        Assert.False(cache.TentarObter<Dados>("b", out _));
    }

    [Fact]
    public void Tipo_diferente_do_guardado_nao_e_devolvido()
    {
        var cache = new CacheDeTelas();
        cache.Guardar("x", new Dados([]));

        Assert.False(cache.TentarObter<Linha>("x", out _));
    }

    [Fact]
    public async Task Gravacao_pela_api_limpa_o_cache_e_leitura_nao()
    {
        var cache = new CacheDeTelas();
        var api = new Mock<IApiSupabase>();
        api.Setup(a => a.ListarAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
           .ReturnsAsync(Array.Empty<JsonElement>());
        var envolvida = new ApiQueLimpaCache(api.Object, cache);

        cache.Guardar("x", new Dados([]));
        await envolvida.ListarAsync("dividas?select=*");
        Assert.True(cache.TentarObter<Dados>("x", out _));

        await envolvida.ChamarFuncaoAsync("aplicar_mudancas", new JsonObject());
        Assert.False(cache.TentarObter<Dados>("x", out _));

        cache.Guardar("x", new Dados([]));
        await envolvida.ExcluirAsync("devedores?id=eq.1");
        Assert.False(cache.TentarObter<Dados>("x", out _));
    }

    [Fact]
    public async Task Gravacao_que_falha_tambem_limpa_o_cache()
    {
        var cache = new CacheDeTelas();
        var api = new Mock<IApiSupabase>();
        api.Setup(a => a.ChamarFuncaoAsync(It.IsAny<string>(), It.IsAny<JsonObject>(), It.IsAny<CancellationToken>()))
           .ThrowsAsync(new HttpRequestException("caiu"));
        var envolvida = new ApiQueLimpaCache(api.Object, cache);
        cache.Guardar("x", new Dados([]));

        await Assert.ThrowsAsync<HttpRequestException>(() => envolvida.ChamarFuncaoAsync("aplicar_mudancas", new JsonObject()));

        Assert.False(cache.TentarObter<Dados>("x", out _));
    }
}
