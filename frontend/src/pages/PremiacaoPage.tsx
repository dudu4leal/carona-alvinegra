import { useCallback, useEffect, useMemo, useState } from 'react';
import { apiErrorMessage, obterPremiacao } from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import CampoBusca from '../components/CampoBusca';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import type { PremiacaoItem } from '../types';

const textosDoItem = (item: PremiacaoItem) => [item.nome];

export default function PremiacaoPage() {
  const [ano, setAno] = useState<number | null>(null);
  const [itens, setItens] = useState<PremiacaoItem[]>([]);
  const [anos, setAnos] = useState<number[]>([]);
  const [busca, setBusca] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async (anoEscolhido?: number) => {
    setCarregando(true);

    try {
      const dados = await obterPremiacao(anoEscolhido);
      setAno(dados.ano);
      setItens(dados.itens);
      setAnos(dados.anos);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  const posicoes = useMemo(
    () => new Map(itens.map((item, indice) => [item.participanteId, indice + 1])),
    [itens],
  );
  const visiveis = useBusca(itens, busca, textosDoItem);

  return (
    <>
      <CabecalhoPagina
        titulo="Premiação do Carona"
        subtitulo={ano === null ? undefined : `Embarcou (ida) em jogos finalizados de ${ano}`}
      />

      <div className="anos" role="group" aria-label="Ano">
        {anos.map((a) => (
          <button
            key={a}
            type="button"
            className={a === ano ? 'ativo' : undefined}
            aria-pressed={a === ano}
            onClick={() => void carregar(a)}
          >
            {a}
          </button>
        ))}
      </div>

      <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />

      {erro && <p className="erro">{erro}</p>}
      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : itens.length === 0 ? (
        <p className="vazio">Nenhuma partida registrada em {ano}.</p>
      ) : visiveis.length === 0 ? (
        <p className="vazio">Nenhum participante encontrado.</p>
      ) : (
        <TabelaRolavel>
          <thead>
            <tr>
              <th>#</th>
              <th>Participante</th>
              <th>Partidas</th>
            </tr>
          </thead>
          <tbody>
            {visiveis.map((item) => (
              <tr key={item.participanteId}>
                <td data-label="#">{posicoes.get(item.participanteId)}</td>
                <td data-label="Participante">{item.nome}</td>
                <td data-label="Partidas">{item.partidas}</td>
              </tr>
            ))}
          </tbody>
        </TabelaRolavel>
      )}
    </>
  );
}
