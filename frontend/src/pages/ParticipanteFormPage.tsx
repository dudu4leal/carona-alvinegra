import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage, cancelarCredito, obterCreditoDoParticipante } from '../api/client';
import { formatarCpf, somenteDigitos } from '../lib/cpf';
import PainelCartao from '../components/PainelCartao';
import TabelaRolavel from '../components/TabelaRolavel';
import type { CreditoDoParticipante, Grupo, Participante, ParticipanteRequest, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];

function formatarData(valor: string): string {
  const [ano, mes, dia] = valor.slice(0, 10).split('-');
  return ano && mes && dia ? `${dia}/${mes}/${ano}` : valor;
}

export default function ParticipanteFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [whatsApp, setWhatsApp] = useState('');
  const [cpf, setCpf] = useState('');
  const [rota, setRota] = useState<Rota | ''>('');
  const [grupoId, setGrupoId] = useState('');
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [credito, setCredito] = useState<CreditoDoParticipante | null>(null);
  const [erroCredito, setErroCredito] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [naoEncontrado, setNaoEncontrado] = useState(false);

  useEffect(() => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    let ativo = true;

    void (async () => {
      try {
        const [participanteRes, gruposRes, creditoRes] = await Promise.all([
          api.get<Participante>(`/api/participantes/${id}`),
          api.get<Grupo[]>('/api/grupos'),
          obterCreditoDoParticipante(id),
        ]);

        if (!ativo) {
          return;
        }

        setNome(participanteRes.data.nome);
        setWhatsApp(participanteRes.data.whatsApp);
        setCpf(participanteRes.data.cpf ?? '');
        setRota(participanteRes.data.rota);
        setGrupoId(participanteRes.data.grupoId ?? '');
        setGrupos(gruposRes.data);
        setCredito(creditoRes);
      } catch (error) {
        if (!ativo) {
          return;
        }

        if (axios.isAxiosError(error) && error.response?.status === 404) {
          setNaoEncontrado(true);
        } else {
          setErro(apiErrorMessage(error));
        }
      } finally {
        if (ativo) {
          setCarregando(false);
        }
      }
    })();

    return () => {
      ativo = false;
    };
  }, [id]);

  async function recarregarCredito() {
    if (!id) {
      return;
    }

    try {
      setCredito(await obterCreditoDoParticipante(id));
      setErroCredito('');
    } catch (error) {
      setErroCredito(apiErrorMessage(error));
    }
  }

  async function cancelarCreditoNaTela(creditoId: string) {
    if (!window.confirm('Cancelar o crédito?')) {
      return;
    }

    try {
      await cancelarCredito(creditoId);
      await recarregarCredito();
    } catch (error) {
      setErroCredito(apiErrorMessage(error));
    }
  }

  function trocarRota(novaRota: Rota | '') {
    setRota(novaRota);

    if (!novaRota) {
      setGrupoId('');
      return;
    }

    const grupoAtual = grupos.find((grupo) => grupo.id === grupoId);

    if (grupoAtual && grupoAtual.rota !== novaRota) {
      setGrupoId('');
    }
  }

  async function salvar(event: FormEvent) {
    event.preventDefault();

    if (!id || !rota) {
      return;
    }

    const payload: ParticipanteRequest = {
      nome,
      whatsApp,
      cpf,
      rota,
      grupoId: grupoId || null,
    };

    try {
      await api.put(`/api/participantes/${id}`, payload);
      navigate('/participantes');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar participante</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/participantes')}>
          Voltar
        </button>
      </section>
    );
  }

  const gruposDaRota = rota ? grupos.filter((grupo) => grupo.rota === rota) : [];

  return (
    <section>
      <h1>Editar participante</h1>

      {erro && <p className="erro">{erro}</p>}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <form onSubmit={(event) => void salvar(event)} className="formulario">
          <label>
            Nome
            <input value={nome} onChange={(event) => setNome(event.target.value)} required />
          </label>

          <label>
            WhatsApp
            <input
              type="tel"
              value={whatsApp}
              onChange={(event) => setWhatsApp(event.target.value)}
              required
            />
          </label>

          <label>
            CPF
            <input
              inputMode="numeric"
              autoComplete="off"
              value={formatarCpf(cpf)}
              onChange={(event) => setCpf(somenteDigitos(event.target.value))}
              required
            />
          </label>

          <label>
            Rota
            <select
              value={rota}
              onChange={(event) => trocarRota(event.target.value as Rota | '')}
              required
            >
              <option value="">Selecione…</option>
              {ROTAS.map((opcao) => (
                <option key={opcao} value={opcao}>
                  {opcao}
                </option>
              ))}
            </select>
          </label>

          <label>
            Grupo (opcional)
            <select value={grupoId} onChange={(event) => setGrupoId(event.target.value)}>
              <option value="">Sem grupo</option>
              {gruposDaRota.map((grupo) => (
                <option key={grupo.id} value={grupo.id}>
                  {grupo.nome}
                </option>
              ))}
            </select>
          </label>

          <div className="acoes">
            <button type="submit" disabled={!rota}>
              Salvar
            </button>
            <button type="button" onClick={() => navigate('/participantes')}>
              Cancelar
            </button>
          </div>
        </form>
      )}

      {credito && (
        <PainelCartao titulo="Créditos" icone="financas">
          <p className="subtitulo">Saldo: {credito.saldo} crédito(s)</p>

          {erroCredito && <p className="erro">{erroCredito}</p>}

          {credito.creditos.length === 0 ? (
            <p className="vazio">Nenhum crédito.</p>
          ) : (
            <TabelaRolavel>
              <thead>
                <tr>
                  <th>Origem</th>
                  <th>Criado em</th>
                  <th>Situação</th>
                  <th>Ações</th>
                </tr>
              </thead>
              <tbody>
                {credito.creditos.map((item) => (
                  <tr key={item.id}>
                    <td data-label="Origem">{item.jogoOrigem ?? '—'}</td>
                    <td data-label="Criado em">{formatarData(item.criadoEm)}</td>
                    <td data-label="Situação">
                      {item.disponivel ? 'Disponível' : item.jogoUso ? `Usado em ${item.jogoUso}` : 'Usado'}
                    </td>
                    <td data-label="Ações">
                      {item.disponivel && (
                        <button
                          type="button"
                          className="perigo"
                          onClick={() => void cancelarCreditoNaTela(item.id)}
                        >
                          Cancelar crédito
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </TabelaRolavel>
          )}
        </PainelCartao>
      )}
    </section>
  );
}
