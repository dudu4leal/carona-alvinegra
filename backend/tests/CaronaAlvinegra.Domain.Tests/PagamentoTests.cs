using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class PagamentoTests
{
    private static readonly DateTime Instante = new(2026, 12, 20, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Novo_NaoPagoESemPagoEm()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());

        Assert.False(pagamento.Pago);
        Assert.Null(pagamento.PagoEm);
        Assert.Equal(OrigemPagamento.Dinheiro, pagamento.Origem);
    }

    [Fact]
    public void MarcarPagoUtc_GravaPagoEPagoEm()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());

        pagamento.MarcarPago(Instante);

        Assert.True(pagamento.Pago);
        Assert.Equal(Instante, pagamento.PagoEm);
    }

    [Fact]
    public void MarcarPago_Remarcar_MantemPagoEmOriginal()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        pagamento.MarcarPago(Instante);

        pagamento.MarcarPago(Instante.AddMinutes(30));

        Assert.True(pagamento.Pago);
        Assert.Equal(Instante, pagamento.PagoEm);
    }

    [Fact]
    public void DesmarcarPago_ZeraPagoEm()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        pagamento.MarcarPago(Instante);

        pagamento.DesmarcarPago();

        Assert.False(pagamento.Pago);
        Assert.Null(pagamento.PagoEm);
    }

    [Fact]
    public void DesmarcarERemarcar_GravaNovoInstante()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        pagamento.MarcarPago(Instante);
        pagamento.DesmarcarPago();

        var novoInstante = Instante.AddHours(1);
        pagamento.MarcarPago(novoInstante);

        Assert.True(pagamento.Pago);
        Assert.Equal(novoInstante, pagamento.PagoEm);
    }

    [Fact]
    public void MarcarPago_DataNaoUtc_LancaDomainException()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        var local = new DateTime(2026, 12, 20, 15, 0, 0, DateTimeKind.Local);

        var erro = Assert.Throws<DomainException>(() => pagamento.MarcarPago(local));

        Assert.Equal("A data do pagamento deve ser UTC.", erro.Message);
        Assert.False(pagamento.Pago);
        Assert.Null(pagamento.PagoEm);
    }

    [Fact]
    public void MarcarPagoComCredito_GravaPagoPagoEmEOrigemCredito()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());

        pagamento.MarcarPagoComCredito(Instante);

        Assert.True(pagamento.Pago);
        Assert.Equal(Instante, pagamento.PagoEm);
        Assert.Equal(OrigemPagamento.Credito, pagamento.Origem);
    }

    [Fact]
    public void MarcarPagoComCredito_JaPagoComCredito_MantemPagoEmOriginal()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        pagamento.MarcarPagoComCredito(Instante);

        pagamento.MarcarPagoComCredito(Instante.AddMinutes(30));

        Assert.True(pagamento.Pago);
        Assert.Equal(Instante, pagamento.PagoEm);
        Assert.Equal(OrigemPagamento.Credito, pagamento.Origem);
    }

    [Fact]
    public void MarcarPagoComCredito_JaPagoEmDinheiro_LancaPagamentoJaMarcado()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        pagamento.MarcarPago(Instante);

        var erro = Assert.Throws<DomainException>(() => pagamento.MarcarPagoComCredito(Instante.AddMinutes(5)));

        Assert.Equal("Pagamento já foi marcado como pago.", erro.Message);
        Assert.Equal(OrigemPagamento.Dinheiro, pagamento.Origem);
        Assert.Equal(Instante, pagamento.PagoEm);
    }

    [Fact]
    public void MarcarPago_EmPagamentoDeCredito_NaoAlteraOrigem()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        pagamento.MarcarPagoComCredito(Instante);

        pagamento.MarcarPago(Instante.AddHours(1));

        Assert.Equal(OrigemPagamento.Credito, pagamento.Origem);
        Assert.Equal(Instante, pagamento.PagoEm);
    }

    [Fact]
    public void DesmarcarPago_VoltaOrigemParaDinheiro()
    {
        var pagamento = new Pagamento(Guid.NewGuid(), Guid.NewGuid());
        pagamento.MarcarPagoComCredito(Instante);

        pagamento.DesmarcarPago();

        Assert.False(pagamento.Pago);
        Assert.Null(pagamento.PagoEm);
        Assert.Equal(OrigemPagamento.Dinheiro, pagamento.Origem);
    }
}
