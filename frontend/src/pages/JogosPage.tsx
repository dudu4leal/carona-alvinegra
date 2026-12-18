import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, apiErrorMessage } from '../api/client';
import type { Adversario, Competicao, Jogo, JogoRequest } from '../types';

export default function JogosPage() {
  const navigate = useNavigate();
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [competicoes, setCompeticoes] = useState<Competicao[]>([]);
  const [adversarios, setAdversarios] = useState<Adversario[]>([]);
  const [competicaoId, setCompeticaoId] = useState('');
  const [adversarioId, setAdversarioId] = useState('');
  const [data, setData] = useState('');
  const [horarioSaida, setHorarioSaida] = useState('');
  const [pontoEmbarque, setPontoEmbarque] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const [jogosRes, competicoesRes, adversariosRes] = await Promise.all([
        api.get<Jogo[]>('/api/jogos'),
        api.get<Competicao[]>('/api/competicoes'),
        api.get<Adversario[]>('/api/adversarios'),
      ]);

      setJogos(jogosRes.data);
      setCompeticoes(competicoesRes.data);
      setAdversarios(adversariosRes.data);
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

  function limpar() {
    setCompeticaoId('');
    setAdversarioId('');
    setData('');
    setHorarioSaida('');
    setPontoEmbarque('');
  }

  function formatarData(valor: string): string {
    const [ano, mes, dia] = valor.slice(0, 10).split('-');
    return ano && mes && dia ? `${dia}/${mes}/${ano}` : valor;
  }

  async function salvar(event: FormEvent) {
    event.preventDefault();

    const payload: JogoRequest = {
      competicaoId,
      adversarioId,
      data,
      horarioSaida,
      pontoEmbarque,
    };

    try {
      await api.post('/api/jogos', payload);
      limpar();
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(jogo: Jogo) {
    const rotulo = `${jogo.competicaoCodigo} — ${jogo.adversarioNome}`;

    if (!window.confirm(`Excluir "${rotulo}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/jogos/${jogo.id}`);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Jogos" subtitulo="Jogos, data, saída e ponto de embarque." />

      {erro && <p className="erro">{erro}</p>}

      <form onSubmit={(event) => void salvar(event)} className="formulario">
        <label>
          Competição
          <select value={competicaoId} onChange={(event) => setCompeticaoId(event.target.value)} required>
            <option value="">Selecione…</option>
            {competicoes.map((competicao) => (
              <option key={competicao.id} value={competicao.id}>
                {competicao.nome} — {competicao.codigo}
              </option>
            ))}
          </select>
        </label>

        <label>
          Adversário
          <select value={adversarioId} onChange={(event) => setAdversarioId(event.target.value)} required>
            <option value="">Selecione…</option>
            {adversarios.map((adversario) => (
              <option key={adversario.id} value={adversario.id}>
                {adversario.nome}
              </option>
            ))}
          </select>
        </label>

        <label>
          Data
          <input type="date" value={data} onChange={(event) => setData(event.target.value)} required />
        </label>

        <label>
          Saída
          <input
            type="time"
            value={horarioSaida}
            onChange={(event) => setHorarioSaida(event.target.value)}
            required
          />
        </label>

        <label>
          Embarque
          <input
            value={pontoEmbarque}
            onChange={(event) => setPontoEmbarque(event.target.value)}
            required
          />
        </label>

        <div className="acoes">
          <button type="submit">Criar</button>
        </div>
      </form>

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <TabelaRolavel>
          <thead>
            <tr>
              <th>Código</th>
              <th>Adversário</th>
              <th>Data</th>
              <th>Saída</th>
              <th>Embarque</th>
              <th>Ações</th>
            </tr>
          </thead>
          <tbody>
            {jogos.length === 0 && (
              <tr>
                <td colSpan={6} className="vazio">Nenhum jogo cadastrado.</td>
              </tr>
            )}

            {jogos.map((jogo) => (
              <tr key={jogo.id}>
                <td data-label="Código"><span className="selo selo-rota">{jogo.competicaoCodigo}</span></td>
                <td data-label="Adversário">{jogo.adversarioNome}</td>
                <td data-label="Data">{formatarData(jogo.data)}</td>
                <td data-label="Saída">{jogo.horarioSaida.slice(0, 5)}</td>
                <td data-label="Embarque">{jogo.pontoEmbarque}</td>
                <td className="td-acoes">
                  <div className="acoes">
                    <button
                      type="button"
                      onClick={() => navigate(`/jogos/${jogo.id}/participantes`)}
                    >
                      Participantes
                    </button>
                    <button type="button" onClick={() => navigate(`/jogos/${jogo.id}/vans`)}>
                      Ver vans
                    </button>
                    <button type="button" onClick={() => navigate(`/jogos/${jogo.id}`)}>
                      Editar
                    </button>
                    <button
                      type="button"
                      className="perigo"
                      onClick={() => void excluir(jogo)}
                    >
                      Excluir
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </TabelaRolavel>
      )}
    </section>
  );
}
