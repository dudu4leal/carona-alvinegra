using CaronaAlvinegra.Application.Dtos;

namespace CaronaAlvinegra.Application.Interfaces;

public interface IVansPdfRenderer
{
    byte[] Gerar(VansPdfModelo modelo);
}
