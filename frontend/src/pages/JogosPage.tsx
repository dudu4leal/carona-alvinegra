import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import CabecalhoOrdenavel from '../components/CabecalhoOrdenavel';
import SeletorOrdenacao from '../components/SeletorOrdenacao';
import CampoBusca from '../components/CampoBusca';
import ModalPreLista from '../components/ModalPreLista';
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, apiErrorMessage, finalizarJogo } from '../api/client';
import { useBusca } from '../hooks/useBusca';
import { useOrdenacao } from '../hooks/useOrdenacao';
import type { Adversario, Competicao, Estadio, Jogo, JogoRequest } from '../types';

type CampoJogo = 'data' | 'adversario';

const CAMPOS_ORDENACAO: { valor: CampoJogo; label: string }[] = [
  { valor: 'data', label: 'Data' },
  { valor: 'adversario', label: 'Adversário' },
];

const textosDoJogo = (jogo: Jogo) => [
  jogo.adversarioNome,
  jogo.competicaoNome,
  jogo.competicaoCodigo,
  jogo.estadioNome ?? '',
  jogo.estadioCidade ?? '',
];

function compararAdversario(a: Jogo, b: Jogo): number {
  return a.adversarioNome.localeCompare(b.adversarioNome, 'pt-BR', { sensitivity: 'base' });
}

function desempatarJogo(a: Jogo, b: Jogo): number {
  return a.data.localeCompare(b.data) || compararAdversario(a, b);
}

export default function JogosPage() {
  const navigate = useNavigate();
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [competicoes, setCompeticoes] = useState<Competicao[]>([]);
  const [adversarios, setAdversarios] = useState<Adversario[]>([]);
  const [estadios, setEstadios] = useState<Estadio[]>([]);
  const [competicaoId, setCompeticaoId] = useState('');
  const [adversarioId, setAdversarioId] = useState('');
  const [estadioId, setEstadioId] = useState('');
  const [data, setData] = useState('');
  const [horarioSaida, setHorarioSaida] = useState('');
  const [pontoEmbarque, setPontoEmbarque] = useState('');
  const [busca, setBusca] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [jogoPreLista, setJogoPreLista] = useState<string | null>(null);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const [jogosRes, competicoesRes, adversariosRes, estadiosRes] = await Promise.all([
        api.get<Jogo[]>('/api/jogos'),
        api.get<Competicao[]>('/api/competicoes'),
        api.get<Adversario[]>('/api/adversarios'),
        api.get<Estadio[]>('/api/estadios'),
      ]);

      setJogos(jogosRes.data);
      setCompeticoes(competicoesRes.data);
      setAdversarios(adversariosRes.data);
      setEstadios(estadiosRes.data);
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

  const comparar = useCallback((a: Jogo, b: Jogo, campo: CampoJogo) => {
    switch (campo) {
      case 'adversario':
        return compararAdversario(a, b);

      case 'data':
      default:
        return a.data.localeCompare(b.data);
    }
  }, []);

  const visiveis = useBusca(jogos, busca, textosDoJogo);
  const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Jogo, CampoJogo>(
    visiveis,
    comparar,
    'data',
    desempatarJogo,
  );

  const termo = busca.trim();

  function limpar() {
    setCompeticaoId('');
    setAdversarioId('');
    setEstadioId('');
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
      estadioId,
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

  async function finalizar(jogo: Jogo) {
    if (
      !window.confirm(
        `Finalizar "${jogo.adversarioNome}"? Depois de finalizado, o jogo não pode mais ser alterado.`,
      )
    ) {
      return;
    }

    try {
      await finalizarJogo(jogo.id);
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
          Estádio
          <select value={estadioId} onChange={(event) => setEstadioId(event.target.value)} required>
            <option value="">Selecione…</option>
            {estadios.map((estadio) => (
              <option key={estadio.id} value={estadio.id}>
                {estadio.nome} — {estadio.cidade}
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
        <>
          <CampoBusca
            valor={busca}
            onChange={setBusca}
            placeholder="Pesquisar por adversário, competição ou estádio"
          />

          <SeletorOrdenacao
            campos={CAMPOS_ORDENACAO}
            campoAtivo={campo}
            direcao={direcao}
            onOrdenar={ordenarPor}
          />

          <TabelaRolavel>
            <thead>
              <tr>
                <th>Código</th>
                <CabecalhoOrdenavel
                  label="Adversário"
                  campo="adversario"
                  campoAtivo={campo}
                  direcao={direcao}
                  onOrdenar={ordenarPor}
                />
                <th>Estádio</th>
                <CabecalhoOrdenavel
                  label="Data"
                  campo="data"
                  campoAtivo={campo}
                  direcao={direcao}
                  onOrdenar={ordenarPor}
                />
                <th>Saída</th>
                <th>Embarque</th>
                <th>Ações</th>
              </tr>
            </thead>
            <tbody>
              {ordenados.length === 0 && (
                <tr>
                  <td colSpan={7} className="vazio">
                    {jogos.length === 0 ? 'Nenhum jogo cadastrado.' : `Nenhum resultado para "${termo}".`}
                  </td>
                </tr>
              )}

              {ordenados.map((jogo) => (
                <tr key={jogo.id}>
                  <td data-label="Código"><span className="selo selo-rota">{jogo.competicaoCodigo}</span></td>
                  <td data-label="Adversário">{jogo.adversarioNome}</td>
                  <td data-label="Estádio">{jogo.estadioNome ? `${jogo.estadioNome} (${jogo.estadioCidade})` : '—'}</td>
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
                      <button type="button" onClick={() => setJogoPreLista(jogo.id)}>
                        Pré-lista
                      </button>
                      <button type="button" onClick={() => navigate(`/jogos/${jogo.id}/vans`)}>
                        Ver vans
                      </button>
                      <button
                        type="button"
                        onClick={() => navigate(`/jogos/${jogo.id}/financas`)}
                      >
                        Financeiro
                      </button>

                      {jogo.finalizado ? (
                        <span className="selo selo-finalizado">Finalizado</span>
                      ) : (
                        <>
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
                          <button type="button" onClick={() => void finalizar(jogo)}>
                            Finalizar
                          </button>
                        </>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </TabelaRolavel>
        </>
      )}

      <ModalPreLista jogoId={jogoPreLista} onFechar={() => setJogoPreLista(null)} />
    </section>
  );
}
