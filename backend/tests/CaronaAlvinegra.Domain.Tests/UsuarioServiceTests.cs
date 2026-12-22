using CaronaAlvinegra.Application;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Services;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Enums;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Domain.Tests;

public class UsuarioServiceTests
{
    private sealed class Cenario
    {
        public FakeUsuariosIdentity Identity { get; } = new();
        public FakeResponsavelVanRepository Responsaveis { get; } = new();
        public FakeParticipanteRepository Participantes { get; } = new();

        public UsuarioService Service => new(Identity, Responsaveis, Participantes);

        public Participante CriarParticipante(string nome, int cpfBase)
        {
            var participante = new Participante(nome, "24999999999", CpfDeTeste.Gerar(cpfBase), Rota.Quitandinha);
            Participantes.Participantes.Add(participante);
            return participante;
        }
    }

    private static CriarUsuarioRequest Request(
        string email = "novo@teste.local",
        string senha = "123456",
        string perfil = Papeis.Admin,
        Guid? participanteId = null) =>
        new(email, senha, perfil, participanteId);

    [Fact]
    public async Task ListarAsync_ListaAdminEResponsavelComNomeEIgnoraSemPapel()
    {
        var cenario = new Cenario();
        var ana = cenario.CriarParticipante("Ana", 1);
        cenario.Identity.Semear("u1", "jones@teste.local", Papeis.Admin);
        cenario.Identity.Semear("u2", "ana@teste.local", Papeis.Responsavel);
        cenario.Identity.Semear("u3", "semperfil@teste.local");
        cenario.Responsaveis.Itens.Add(new ResponsavelVan("u2", ana.Id));

        var usuarios = await cenario.Service.ListarAsync();

        Assert.Equal(new[] { "ana@teste.local", "jones@teste.local" }, usuarios.Select(u => u.Email).ToArray());
        var responsavel = usuarios[0];
        Assert.Equal("u2", responsavel.Id);
        Assert.Equal(Papeis.Responsavel, responsavel.Perfil);
        Assert.Equal(ana.Id, responsavel.ParticipanteId);
        Assert.Equal("Ana", responsavel.ParticipanteNome);
        var admin = usuarios[1];
        Assert.Equal(Papeis.Admin, admin.Perfil);
        Assert.Null(admin.ParticipanteId);
        Assert.Null(admin.ParticipanteNome);
    }

    [Fact]
    public async Task ListarAsync_ResponsavelSemVinculoOuParticipanteInexistente_DevolveNulo()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "a@teste.local", Papeis.Responsavel);
        cenario.Identity.Semear("u2", "b@teste.local", Papeis.Responsavel);
        cenario.Responsaveis.Itens.Add(new ResponsavelVan("u2", Guid.NewGuid()));

        var usuarios = await cenario.Service.ListarAsync();

        Assert.All(usuarios, usuario =>
        {
            Assert.Equal(Papeis.Responsavel, usuario.Perfil);
            Assert.Null(usuario.ParticipanteId);
            Assert.Null(usuario.ParticipanteNome);
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("sem-arroba")]
    public async Task CriarAsync_EmailInvalido_Lanca(string email)
    {
        var cenario = new Cenario();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.CriarAsync(Request(email: email)));

        Assert.Equal("Informe um e-mail válido.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_PerfilInvalido_Lanca()
    {
        var cenario = new Cenario();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.CriarAsync(Request(perfil: "Chefe")));

        Assert.Equal("Perfil inválido.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_SenhaCurta_Lanca()
    {
        var cenario = new Cenario();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.CriarAsync(Request(senha: "12345")));

        Assert.Equal("A senha deve ter ao menos 6 caracteres.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_ResponsavelSemParticipante_Lanca()
    {
        var cenario = new Cenario();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.CriarAsync(Request(perfil: Papeis.Responsavel)));

        Assert.Equal("Selecione o participante responsável.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_ParticipanteInexistente_Lanca()
    {
        var cenario = new Cenario();

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.CriarAsync(Request(perfil: Papeis.Responsavel, participanteId: Guid.NewGuid())));

        Assert.Equal("Participante não encontrado.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_ParticipanteJaComAcesso_Lanca()
    {
        var cenario = new Cenario();
        var ana = cenario.CriarParticipante("Ana", 1);
        cenario.Responsaveis.Itens.Add(new ResponsavelVan("u-existente", ana.Id));

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.CriarAsync(Request(perfil: Papeis.Responsavel, participanteId: ana.Id)));

        Assert.Equal("Este participante já possui um acesso.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_EmailRepetido_Lanca()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "novo@teste.local", Papeis.Admin);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.CriarAsync(Request()));

        Assert.Equal("E-mail já cadastrado.", ex.Message);
    }

    [Fact]
    public async Task CriarAsync_Admin_CriaSemVinculo()
    {
        var cenario = new Cenario();

        var resposta = await cenario.Service.CriarAsync(Request(email: "  admin@teste.local  "));

        Assert.Equal("admin@teste.local", resposta.Email);
        Assert.Equal(Papeis.Admin, resposta.Perfil);
        Assert.Null(resposta.ParticipanteId);
        Assert.Null(resposta.ParticipanteNome);
        Assert.Contains(Papeis.Admin, cenario.Identity.PapeisDe(resposta.Id));
        Assert.Empty(cenario.Responsaveis.Itens);
    }

    [Fact]
    public async Task CriarAsync_Responsavel_CriaVinculo()
    {
        var cenario = new Cenario();
        var ana = cenario.CriarParticipante("Ana", 1);

        var resposta = await cenario.Service.CriarAsync(
            Request(email: "ana@teste.local", perfil: Papeis.Responsavel, participanteId: ana.Id));

        Assert.Equal(Papeis.Responsavel, resposta.Perfil);
        Assert.Equal(ana.Id, resposta.ParticipanteId);
        Assert.Equal("Ana", resposta.ParticipanteNome);
        Assert.Contains(Papeis.Responsavel, cenario.Identity.PapeisDe(resposta.Id));
        var vinculo = Assert.Single(cenario.Responsaveis.Itens);
        Assert.Equal(resposta.Id, vinculo.UsuarioId);
        Assert.Equal(ana.Id, vinculo.ParticipanteId);
    }

    [Fact]
    public async Task CriarAsync_FalhaAoAdicionarPapel_ExcluiUsuarioCriado()
    {
        var cenario = new Cenario();
        cenario.Identity.FalharAdicionarPapel = true;

        await Assert.ThrowsAsync<DomainException>(() => cenario.Service.CriarAsync(Request()));

        Assert.Empty(await cenario.Identity.ListarAsync());
    }

    [Fact]
    public async Task ExcluirAsync_Inexistente_RetornaFalse()
    {
        var cenario = new Cenario();

        Assert.False(await cenario.Service.ExcluirAsync("nao-existe", "u1"));
    }

    [Fact]
    public async Task ExcluirAsync_ProprioUsuario_Lanca()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "jones@teste.local", Papeis.Admin);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.ExcluirAsync("u1", "u1"));

        Assert.Equal("Não é possível excluir o próprio usuário.", ex.Message);
    }

    [Fact]
    public async Task ExcluirAsync_UltimoAdmin_Lanca()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "jones@teste.local", Papeis.Admin);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Service.ExcluirAsync("u1", "u2"));

        Assert.Equal("Não é possível excluir o último administrador.", ex.Message);
    }

    [Fact]
    public async Task ExcluirAsync_OutroAdminComDoisAdmins_RetornaTrue()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "jones@teste.local", Papeis.Admin);
        cenario.Identity.Semear("u2", "outro@teste.local", Papeis.Admin);

        var excluiu = await cenario.Service.ExcluirAsync("u2", "u1");

        Assert.True(excluiu);
        Assert.Null(await cenario.Identity.ObterAsync("u2"));
    }

    [Fact]
    public async Task ExcluirAsync_Responsavel_RemoveVinculoERetornaTrue()
    {
        var cenario = new Cenario();
        var ana = cenario.CriarParticipante("Ana", 1);
        cenario.Identity.Semear("u1", "jones@teste.local", Papeis.Admin);
        cenario.Identity.Semear("u2", "ana@teste.local", Papeis.Responsavel);
        cenario.Responsaveis.Itens.Add(new ResponsavelVan("u2", ana.Id));

        var excluiu = await cenario.Service.ExcluirAsync("u2", "u1");

        Assert.True(excluiu);
        Assert.Null(await cenario.Identity.ObterAsync("u2"));
        Assert.Empty(cenario.Responsaveis.Itens);
    }

    [Fact]
    public async Task GarantirAdministradorAsync_JaExisteAdmin_NaoAlteraNada()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "jones@teste.local", Papeis.Admin);
        cenario.Identity.Semear("u2", "legado@teste.local");

        var promovido = await cenario.Service.GarantirAdministradorAsync("jones@teste.local");

        Assert.Null(promovido);
        Assert.Empty(cenario.Identity.PapeisDe("u2"));
    }

    [Fact]
    public async Task GarantirAdministradorAsync_SemAdmin_PromoveOEmailSemeado()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "legado@teste.local");
        cenario.Identity.Semear("u2", "outro@teste.local");

        var promovido = await cenario.Service.GarantirAdministradorAsync("LEGADO@TESTE.LOCAL");

        Assert.Equal("legado@teste.local", promovido);
        Assert.Contains(Papeis.Admin, cenario.Identity.PapeisDe("u1"));
        Assert.Empty(cenario.Identity.PapeisDe("u2"));
    }

    [Fact]
    public async Task GarantirAdministradorAsync_SemAdminESemEmailSemeado_PromoveOUnicoSemPapel()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "admin@teste.local");
        cenario.Identity.Semear("u2", "responsavel@teste.local", Papeis.Responsavel);

        var promovido = await cenario.Service.GarantirAdministradorAsync(null);

        Assert.Equal("admin@teste.local", promovido);
        Assert.Contains(Papeis.Admin, cenario.Identity.PapeisDe("u1"));
        Assert.Equal(new[] { Papeis.Responsavel }, cenario.Identity.PapeisDe("u2").ToArray());
    }

    [Fact]
    public async Task GarantirAdministradorAsync_SemAdminEVariosSemPapel_NaoPromoveNinguem()
    {
        var cenario = new Cenario();
        cenario.Identity.Semear("u1", "a@teste.local");
        cenario.Identity.Semear("u2", "b@teste.local");

        var promovido = await cenario.Service.GarantirAdministradorAsync("naoexiste@teste.local");

        Assert.Null(promovido);
        Assert.Empty(cenario.Identity.PapeisDe("u1"));
        Assert.Empty(cenario.Identity.PapeisDe("u2"));
    }

    [Fact]
    public async Task GarantirAdministradorAsync_SemUsuarios_NaoFazNada()
    {
        var cenario = new Cenario();

        Assert.Null(await cenario.Service.GarantirAdministradorAsync("jones@teste.local"));
    }
}
