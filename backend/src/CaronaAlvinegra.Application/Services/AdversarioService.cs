using CaronaAlvinegra.Application.Dtos;
using CaronaAlvinegra.Application.Interfaces;
using CaronaAlvinegra.Domain.Entities;
using CaronaAlvinegra.Domain.Exceptions;

namespace CaronaAlvinegra.Application.Services;

public class AdversarioService
{
    private const int TamanhoMaximoLogoBytes = 512 * 1024;

    private static readonly string[] TiposDeLogoPermitidos =
    {
        "image/png", "image/jpeg", "image/webp"
    };

    private readonly IAdversarioRepository _adversarios;
    private readonly IJogoRepository _jogos;

    public AdversarioService(IAdversarioRepository adversarios, IJogoRepository jogos)
    {
        _adversarios = adversarios;
        _jogos = jogos;
    }

    public async Task<AdversarioResponse> CriarAsync(AdversarioRequest request)
    {
        var nome = (request.Nome ?? string.Empty).Trim();

        if (await _adversarios.ExistsByNomeAsync(nome))
            throw new DomainException("Já existe um adversário com este nome.");

        var adversario = new Adversario(nome);

        await _adversarios.AddAsync(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    public async Task<List<AdversarioResponse>> ListarAsync()
    {
        var adversarios = await _adversarios.GetAllAsync();
        return adversarios.Select(ParaResponse).ToList();
    }

    public async Task<AdversarioResponse?> ObterAsync(Guid id)
    {
        var adversario = await _adversarios.GetByIdAsync(id);
        return adversario is null ? null : ParaResponse(adversario);
    }

    public async Task<AdversarioResponse?> AtualizarAsync(Guid id, AdversarioRequest request)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return null;

        var nome = (request.Nome ?? string.Empty).Trim();

        if (await _adversarios.ExistsByNomeAsync(nome, id))
            throw new DomainException("Já existe um adversário com este nome.");

        adversario.Atualizar(nome);
        _adversarios.Update(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    public async Task<AdversarioResponse?> DefinirLogoAsync(Guid id, AdversarioLogoRequest request)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return null;

        var (bytes, contentType) = InterpretarLogo(request.Logo);

        adversario.DefinirLogo(bytes, contentType);
        _adversarios.Update(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    public async Task<AdversarioResponse?> RemoverLogoAsync(Guid id)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return null;

        adversario.RemoverLogo();
        _adversarios.Update(adversario);
        await _adversarios.SaveChangesAsync();

        return ParaResponse(adversario);
    }

    public async Task<ExclusaoResult> ExcluirAsync(Guid id)
    {
        var adversario = await _adversarios.GetByIdAsync(id);

        if (adversario is null)
            return ExclusaoResult.NotFound;

        if (await _jogos.ExistsByAdversarioAsync(id))
            return ExclusaoResult.Conflito;

        _adversarios.Remove(adversario);
        await _adversarios.SaveChangesAsync();

        return ExclusaoResult.Ok;
    }

    private static (byte[] Bytes, string ContentType) InterpretarLogo(string? dataUrl)
    {
        const string marcador = ";base64,";
        const string formatoInvalido = "Logo inválida. Envie a imagem em data URL base64.";

        var bruto = dataUrl ?? string.Empty;
        var posicao = bruto.IndexOf(marcador, StringComparison.Ordinal);

        if (!bruto.StartsWith("data:", StringComparison.Ordinal) || posicao < 0)
            throw new DomainException(formatoInvalido);

        var contentType = bruto[5..posicao];

        if (!TiposDeLogoPermitidos.Contains(contentType))
            throw new DomainException("Tipo de logo não permitido. Use PNG, JPEG ou WebP.");

        byte[] bytes;

        try
        {
            bytes = Convert.FromBase64String(bruto[(posicao + marcador.Length)..]);
        }
        catch (FormatException)
        {
            throw new DomainException(formatoInvalido);
        }

        if (bytes.Length == 0)
            throw new DomainException(formatoInvalido);

        if (bytes.Length > TamanhoMaximoLogoBytes)
            throw new DomainException("A logo deve ter no máximo 512 KB.");

        return (bytes, contentType);
    }

    private static AdversarioResponse ParaResponse(Adversario adversario) =>
        new(
            adversario.Id,
            adversario.Nome,
            adversario.Logo is null || adversario.LogoContentType is null
                ? null
                : $"data:{adversario.LogoContentType};base64,{Convert.ToBase64String(adversario.Logo)}");
}
