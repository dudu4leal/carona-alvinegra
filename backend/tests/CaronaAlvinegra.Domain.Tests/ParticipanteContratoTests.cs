using System.Text.Json;
using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Tests;

public class ParticipanteContratoTests
{
    [Fact]
    public void CreateRequest_SemRota_FalhaNaDesserializacao()
    {
        var json = """{"nome":"Jones","whatsApp":"24999999999","grupoId":null}""";

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<ParticipanteCreateRequest>(json));
    }

    [Fact]
    public void CreateRequest_ComRotaValida_Desserializa()
    {
        var json = """{"nome":"Jones","whatsApp":"24999999999","rota":"Bingen","grupoId":null}""";

        var request = JsonSerializer.Deserialize<ParticipanteCreateRequest>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
            });

        Assert.NotNull(request);
        Assert.Equal(Rota.Bingen, request!.Rota);
        Assert.Null(request.GrupoId);
    }

    [Fact]
    public void CreateRequest_ComRotaECpf_DesserializaCpf()
    {
        var json = """{"nome":"Jones","whatsApp":"24999999999","rota":"Bingen","grupoId":null,"cpf":"52998224725"}""";

        var request = JsonSerializer.Deserialize<ParticipanteCreateRequest>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
            });

        Assert.NotNull(request);
        Assert.Equal("52998224725", request!.Cpf);
    }

    [Fact]
    public void CreateRequest_SemCpf_DesserializaCpfNulo()
    {
        var json = """{"nome":"Jones","whatsApp":"24999999999","rota":"Bingen","grupoId":null}""";

        var request = JsonSerializer.Deserialize<ParticipanteCreateRequest>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
            });

        Assert.NotNull(request);
        Assert.Null(request!.Cpf);
    }

    [Fact]
    public void UpdateRequest_SemRota_FalhaNaDesserializacao()
    {
        var json = """{"nome":"Jones","whatsApp":"24999999999","grupoId":null}""";

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<ParticipanteUpdateRequest>(json));
    }
}
