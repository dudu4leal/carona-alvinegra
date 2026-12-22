import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiErrorMessage, obterPainel } from '../api/client';
import BarraProgresso from '../components/BarraProgresso';
import CabecalhoPagina from '../components/CabecalhoPagina';
import Icone from '../components/Icone';
import PainelCartao from '../components/PainelCartao';
import ModalPreLista from '../components/ModalPreLista';
import { iniciais } from '../lib/iniciais';
import { baixarPdfVans } from '../lib/pdfVans';
import type { JogoPainel, PainelResposta, RotaResumo } from '../types';

function formatarDataCurta(valor: string): string {
  const [ano, mes, dia] = valor.slice(0, 10).split('-');
  return ano && mes && dia ? `${dia}/${mes}` : valor;
}

function formatarDataSemana(valor: string): string {
  const [ano, mes, dia] = valor.slice(0, 10).split('-');

  if (!ano || !mes || !dia) {
    return valor;
  }

  const data = new Date(Number(ano), Number(mes) - 1, Number(dia));
  const semana = data.toLocaleDateString('pt-BR', { weekday: 'long' });

  return `${dia}/${mes}, ${semana}`;
}

function textoContagem(dias: number | null, ehDiaDoJogo: boolean): string {
  if (ehDiaDoJogo) {
    return 'Hoje';
  }

  if (dias === 1) {
    return 'Amanhã';
  }

  return `Em ${dias ?? 0} dias`;
}

function Medalhao({ jogo }: { jogo: JogoPainel }) {
  return (
    <span className="medalhao">
      {jogo.adversarioLogo ? <img src={jogo.adversarioLogo} alt="" /> : iniciais(jogo.adversarioNome)}
    </span>
  );
}

interface HeroiProps {
  painel: PainelResposta;
  onPreLista: (jogoId: string) => void;
  onPdfVans: (jogoId: string) => void;
  gerandoPdf: boolean;
}

function Heroi({ painel, onPreLista, onPdfVans, gerandoPdf }: HeroiProps) {
  const jogo = painel.proximoJogo;

  if (!jogo) {
    return (
      <article className="heroi">
        <div className="estado-vazio">
          <p>Nenhum jogo futuro cadastrado.</p>
          <Link to="/jogos">Ver jogos</Link>
        </div>
      </article>
    );
  }

  return (
    <article className="heroi">
      <div className="heroi-topo">
        <Medalhao jogo={jogo} />
        <h2>Botafogo × {jogo.adversarioNome}</h2>
        <span className="selo selo-contagem">
          {textoContagem(painel.diasAteProximoJogo, painel.ehDiaDoJogo)}
        </span>
      </div>

      <div className="heroi-dados">
        <span className="selo">{jogo.competicaoCodigo}</span>
        <span className="selo">{jogo.competicaoNome}</span>
        <span className="selo">{formatarDataSemana(jogo.data)}</span>
        <span className="selo">Saída {jogo.horarioSaida.slice(0, 5)}</span>
        <span className="selo">{jogo.pontoEmbarque}</span>
        {jogo.estadioNome && <span className="selo">Estádio: {jogo.estadioNome}</span>}
      </div>

      <div className="acoes">
        <Link className="botao-link" to={`/alocacao?jogo=${jogo.id}`}>
          Alocação
        </Link>
        <button type="button" className="botao-link" onClick={() => onPreLista(jogo.id)}>
          Pré-lista
        </button>
        <button
          type="button"
          className="botao-link"
          disabled={gerandoPdf}
          onClick={() => onPdfVans(jogo.id)}
        >
          {gerandoPdf ? 'Gerando…' : 'PDF das vans'}
        </button>
        <Link className="botao-link" to={`/lista?jogo=${jogo.id}`}>
          Lista oficial
        </Link>
        <Link
          className={painel.ehDiaDoJogo ? 'botao-link destaque' : 'botao-link'}
          to={`/dia-do-jogo?jogo=${jogo.id}`}
        >
          Dia do jogo
        </Link>
        <Link className="botao-link" to={`/jogos/${jogo.id}/participantes`}>
          Convocação
        </Link>
        <Link className="botao-link" to={`/jogos/${jogo.id}/financas`}>
          Financeiro
        </Link>
      </div>
    </article>
  );
}

function BlocoRota({ rota }: { rota: RotaResumo }) {
  return (
    <div className="bloco">
      <h3>{rota.rota}</h3>
      <p>
        {rota.confirmados} de {rota.capacidadeVan}
      </p>
      <BarraProgresso
        valor={rota.confirmados}
        maximo={rota.capacidadeVan}
        marca={rota.ocupacaoMinimaVan}
        rotulo={`Ocupação da rota ${rota.rota}`}
      />
      <p>
        <span className={rota.vanPossivel ? 'selo selo-pago' : 'selo selo-parcial'}>
          {rota.vanPossivel ? 'Van possível' : `Faltam ${rota.faltamParaVan}`}
        </span>
      </p>
      <p className="subtitulo">{rota.mensagem}</p>
      <p className="vazio">{rota.pendentes} pendentes</p>
    </div>
  );
}

function OcupacaoPorRota({ painel }: { painel: PainelResposta }) {
  const jogo = painel.proximoJogo;

  return (
    <PainelCartao
      titulo="Ocupação por rota"
      icone="alocacao"
      acao={jogo ? <Link to={`/alocacao?jogo=${jogo.id}`}>Abrir alocação</Link> : undefined}
    >
      {painel.rotas.length === 0 ? (
        <div className="estado-vazio">
          <p>Nenhum convocado neste jogo ainda.</p>
          {jogo ? (
            <Link to={`/jogos/${jogo.id}/participantes`}>Convocar</Link>
          ) : (
            <Link to="/jogos">Ver jogos</Link>
          )}
        </div>
      ) : (
        painel.rotas.map((rota) => <BlocoRota key={rota.rota} rota={rota} />)
      )}
    </PainelCartao>
  );
}

function Pagamentos({ painel }: { painel: PainelResposta }) {
  const jogo = painel.proximoJogo;
  const { pagos, total, naoPagos } = painel.convocacao;

  return (
    <PainelCartao
      titulo="Pagamentos"
      icone="pagamentos"
      acao={jogo ? <Link to={`/pagamentos?jogo=${jogo.id}`}>Abrir pagamentos</Link> : undefined}
    >
      {total === 0 ? (
        <div className="estado-vazio">
          <p>Nenhum convocado neste jogo ainda.</p>
        </div>
      ) : (
        <>
          <div className="kpi">
            <span className="kpi-valor">
              {pagos} de {total}
            </span>
            <span className="kpi-rotulo">Pagos</span>
          </div>
          <BarraProgresso valor={pagos} maximo={total} rotulo="Pagamentos do próximo jogo" />
          <p className="vazio">{naoPagos} não pagos</p>
        </>
      )}
    </PainelCartao>
  );
}

function ProximosJogos({ painel }: { painel: PainelResposta }) {
  return (
    <PainelCartao titulo="Próximos jogos" icone="jogos">
      {painel.proximosJogos.length === 0 ? (
        <div className="estado-vazio">
          <p>Nenhum jogo futuro cadastrado.</p>
          <Link to="/jogos">Ver jogos</Link>
        </div>
      ) : (
        <>
          <ul className="lista-proximos">
            {painel.proximosJogos.map((jogo) => (
              <li key={jogo.id}>
                <Link to={`/alocacao?jogo=${jogo.id}`}>
                  <Medalhao jogo={jogo} />
                  <span>{jogo.adversarioNome}</span>
                  <span className="selo selo-rota">{jogo.competicaoCodigo}</span>
                  <span className="quando">
                    {formatarDataCurta(jogo.data)} · {jogo.horarioSaida.slice(0, 5)}
                  </span>
                </Link>
              </li>
            ))}
          </ul>
          <p className="vazio">
            {painel.jogosFuturos} jogos futuros
            {painel.jogosFuturos > 5 ? ` … e mais ${painel.jogosFuturos - 5}` : ''}
          </p>
        </>
      )}
    </PainelCartao>
  );
}

function Cadastros({ cadastros }: { cadastros: PainelResposta['cadastros'] }) {
  const itens = [
    { para: '/participantes', valor: cadastros.participantes, rotulo: 'Participantes' },
    { para: '/grupos', valor: cadastros.grupos, rotulo: 'Grupos' },
    { para: '/adversarios', valor: cadastros.adversarios, rotulo: 'Adversários' },
    { para: '/competicoes', valor: cadastros.competicoes, rotulo: 'Competições' },
    { para: '/estadios', valor: cadastros.estadios, rotulo: 'Estádios' },
  ];

  return (
    <PainelCartao titulo="Cadastros" icone="grupos">
      <div className="kpis">
        {itens.map((item) => (
          <Link key={item.para} className="kpi" to={item.para}>
            <span className="kpi-valor">{item.valor}</span>
            <span className="kpi-rotulo">{item.rotulo}</span>
          </Link>
        ))}
      </div>
    </PainelCartao>
  );
}

export default function InicioPage() {
  const [painel, setPainel] = useState<PainelResposta | null>(null);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [jogoPreLista, setJogoPreLista] = useState<string | null>(null);
  const [gerandoPdf, setGerandoPdf] = useState(false);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      setPainel(await obterPainel());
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

  async function gerarPdfVans(jogoId: string) {
    if (gerandoPdf) {
      return;
    }

    setGerandoPdf(true);

    try {
      await baixarPdfVans(jogoId);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setGerandoPdf(false);
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Início" subtitulo="Próximo jogo e atalhos da operação.">
        <button type="button" onClick={() => void carregar()} disabled={carregando}>
          <Icone nome="atualizar" tamanho={15} />
          Atualizar
        </button>
      </CabecalhoPagina>

      {erro && <p className="erro">{erro}</p>}

      {carregando && !painel ? (
        <div className="painel-grid" aria-hidden="true">
          <div className="esqueleto heroi-esqueleto" />
          <div className="esqueleto" />
          <div className="esqueleto" />
          <div className="esqueleto" />
        </div>
      ) : (
        painel && (
          <div className="painel-grid">
            <Heroi
              painel={painel}
              onPreLista={setJogoPreLista}
              onPdfVans={(jogoId) => void gerarPdfVans(jogoId)}
              gerandoPdf={gerandoPdf}
            />
            <OcupacaoPorRota painel={painel} />
            <Pagamentos painel={painel} />
            <ProximosJogos painel={painel} />
            <Cadastros cadastros={painel.cadastros} />
          </div>
        )
      )}

      <ModalPreLista jogoId={jogoPreLista} onFechar={() => setJogoPreLista(null)} />
    </section>
  );
}
