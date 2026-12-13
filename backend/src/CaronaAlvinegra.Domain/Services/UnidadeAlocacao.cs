using CaronaAlvinegra.Domain.Enums;

namespace CaronaAlvinegra.Domain.Services;

public sealed record UnidadeAlocacao(Guid? GrupoId, IReadOnlyList<Guid> ParticipanteIds, Rota Rota)
{
    public int Tamanho => ParticipanteIds.Count;

    public Guid ChaveOrdenacao => GrupoId ?? ParticipanteIds[0];
}
