import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage, obterAlocacao, obterResumo } from '../api/client';
import { baixarPdfVans } from '../lib/pdfVans';
import type { Alocacao, Grupo, Jogo, Participante, Rota, RotaResumo } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
const CAPACIDADE_VAN = 15;
const CAPACIDADE_SPIN = 6;

export default function JogoVansPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [jogo, setJogo] = useState<Jogo | null>(null);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [alocacoes, setAlocacoes] = useState<Alocacao[]>([]);
  const [resumo, setResumo] = useState<RotaResumo[]>([]);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [naoEncontrado, setNaoEncontrado] = useState(false);
  const [gerandoPdf, setGerandoPdf] = useState(false);

  const carregar = useCallback(async () => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    setCarregando(true);

    try {
      const [jogoRes, participantesRes, gruposRes, alocacoesRes, resumoRes] =
        await Promise.all([
          api.get<Jogo>(`/api/jogos/${id}`),
          api.get<Participante[]>('/api/participantes'),
          api.get<Grupo[]>('/api/grupos'),
          obterAlocacao(id),
          obterResumo(id),
        ]);

      setJogo(jogoRes.data);
      setParticipantes(participantesRes.data);
      setGrupos(gruposRes.data);
      setAlocacoes(alocacoesRes);
      setResumo(resumoRes);
      setErro('');
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 404) {
        setNaoEncontrado(true);
      } else {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setCarregando(false);
    }
  }, [id]);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  const participantePorId = useMemo(
    () => new Map(participantes.map((participante) => [participante.id, participante])),
    [participantes],
  );

  const grupoPorId = useMemo(
    () => new Map(grupos.map((grupo) => [grupo.id, grupo])),
    [grupos],
  );

  function rotulo(participanteId: string): string {
    const participante = participantePorId.get(participanteId);
    const grupo = participante?.grupoId ? grupoPorId.get(participante.grupoId) : undefined;

    if (!participante) {
      return '(participante removido)';
    }

    return grupo ? `${participante.nome} (${grupo.nome})` : participante.nome;
  }

  /** Rota da pessoa quando ela está num veículo de outra rota (movimento manual). */
  function rotaDeOrigem(participanteId: string, rota: Rota): Rota | null {
    const participante = participantePorId.get(participanteId);

    return participante && participante.rota !== rota ? participante.rota : null;
  }

  const rotas = ROTAS.filter((rota) => alocacoes.some((a) => a.rota === rota));

  if (naoEncontrado) {
    return (
      <section>
        <h1>Vans do jogo</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/jogos')}>
          Voltar
        </button>
      </section>
    );
  }

  if (carregando) {
    return (
      <section>
        <h1>Vans do jogo</h1>
        <p className="carregando">Carregando…</p>
      </section>
    );
  }

  async function gerarPdf() {
    if (!id || gerandoPdf) {
      return;
    }

    setGerandoPdf(true);

    try {
      await baixarPdfVans(id);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setGerandoPdf(false);
    }
  }

  return (
    <section>
      <h1>Vans do jogo</h1>

      {erro && <p className="erro">{erro}</p>}

      <div className="formulario">
        <p>
          <strong>
            {jogo?.competicaoCodigo} — {jogo?.adversarioNome}
          </strong>
          {jogo?.estadioNome && ` · Estádio: ${jogo.estadioNome} (${jogo.estadioCidade})`}
        </p>
        <button type="button" onClick={() => navigate('/jogos')}>
          Voltar
        </button>
        <button type="button" onClick={() => navigate('/alocacao')}>
          Editar alocação
        </button>
        <button type="button" onClick={() => void gerarPdf()} disabled={gerandoPdf}>
          {gerandoPdf ? 'Gerando…' : 'Gerar PDF'}
        </button>
      </div>

      {rotas.length === 0 ? (
        <p className="vazio">Nenhuma van ou spin. Rode a alocação.</p>
      ) : (
        rotas.map((rota) => {
          const alocacao = alocacoes.find((item) => item.rota === rota);
          const dadosRota = resumo.find((item) => item.rota === rota);
          const escalados = alocacao?.participantesEscalados ?? [];
          const pendentes = alocacao?.participantesPendentes ?? [];

          return (
            <article key={rota} className="cartao">
              <h2>Rota {rota}</h2>

              {dadosRota && (
                <p className={dadosRota.vanPossivel ? 'aviso' : 'erro'}>
                  {dadosRota.mensagem}
                </p>
              )}

              {alocacao && alocacao.vans.length > 0 ? (
                alocacao.vans.map((van, indice) => (
                  <div key={van.id} className="bloco">
                    <h3>
                      Van {indice + 1} · {van.ocupacao}/{CAPACIDADE_VAN}
                      {van.motorista ? ` · Motorista: ${van.motorista}` : ''}
                    </h3>
                    <ol>
                      {van.participanteIds.map((participanteId) => {
                        const origem = rotaDeOrigem(participanteId, rota);

                        return (
                          <li key={participanteId}>
                            {rotulo(participanteId)}
                            {origem && <span className="selo selo-rota">{origem}</span>}
                            {participanteId === van.responsavelId ? ' (Resp)' : ''}
                          </li>
                        );
                      })}
                    </ol>
                  </div>
                ))
              ) : (
                <p className="vazio">Nenhuma van nesta rota.</p>
              )}

              {alocacao?.spin && (
                <div className="bloco">
                  <h3>
                    Spin · {alocacao.spin.ocupacao}/{CAPACIDADE_SPIN}
                  </h3>
                  <ol>
                    {alocacao.spin.participanteIds.map((participanteId) => {
                      const origem = rotaDeOrigem(participanteId, rota);

                      return (
                        <li key={participanteId}>
                          {rotulo(participanteId)}
                          {origem && <span className="selo selo-rota">{origem}</span>}
                        </li>
                      );
                    })}
                  </ol>
                </div>
              )}

              {(escalados.length > 0 || pendentes.length > 0) && (
                <div className="bloco">
                  <h3>Não alocados</h3>

                  {escalados.length > 0 && (
                    <p>
                      Em espera ({escalados.length}):{' '}
                      {escalados.map((participanteId) => rotulo(participanteId)).join(', ')}
                    </p>
                  )}

                  {pendentes.length > 0 && (
                    <p>
                      Sem pagamento ({pendentes.length}):{' '}
                      {pendentes.map((participanteId) => rotulo(participanteId)).join(', ')}
                    </p>
                  )}
                </div>
              )}
            </article>
          );
        })
      )}
    </section>
  );
}
