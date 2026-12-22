import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  apiErrorMessage,
  atualizarParametrosFinanceiros,
  obterFinancas,
  obterParametrosFinanceiros,
} from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import CabecalhoOrdenavel from '../components/CabecalhoOrdenavel';
import CampoBusca from '../components/CampoBusca';
import PainelCartao from '../components/PainelCartao';
import SeletorOrdenacao from '../components/SeletorOrdenacao';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import { useOrdenacao } from '../hooks/useOrdenacao';
import { formatarMoeda, formatarPercentual } from '../lib/moeda';
import type { FinancasGeral, FinancasJogoResumo } from '../types';

type CampoFinancas = 'data' | 'lucro';

const CAMPOS_ORDENACAO: { valor: CampoFinancas; label: string }[] = [
  { valor: 'data', label: 'Data' },
  { valor: 'lucro', label: 'Lucro' },
];

const textosDoJogo = (jogo: FinancasJogoResumo) => [
  jogo.adversarioNome,
  jogo.competicaoNome,
  jogo.competicaoCodigo,
];

function compararAdversario(a: FinancasJogoResumo, b: FinancasJogoResumo): number {
  return a.adversarioNome.localeCompare(b.adversarioNome, 'pt-BR', { sensitivity: 'base' });
}

function desempatar(a: FinancasJogoResumo, b: FinancasJogoResumo): number {
  return compararAdversario(a, b) || a.data.localeCompare(b.data);
}

function formatarData(valor: string): string {
  const [ano, mes, dia] = valor.slice(0, 10).split('-');
  return ano && mes && dia ? `${dia}/${mes}/${ano}` : valor;
}

export default function FinancasPage() {
  const [ano, setAno] = useState<number | null>(null);
  const [dados, setDados] = useState<FinancasGeral | null>(null);
  const [busca, setBusca] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const [valorParticipante, setValorParticipante] = useState('');
  const [valorVan, setValorVan] = useState('');
  const [valorSpin, setValorSpin] = useState('');
  const [salvando, setSalvando] = useState(false);

  const carregar = useCallback(async (anoEscolhido: number | null) => {
    setCarregando(true);

    try {
      const resposta = await obterFinancas(anoEscolhido ?? undefined);
      setDados(resposta);
      setAno(resposta.ano);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  const carregarParametros = useCallback(async () => {
    try {
      const parametros = await obterParametrosFinanceiros();
      setValorParticipante(String(parametros.valorParticipante));
      setValorVan(String(parametros.valorVan));
      setValorSpin(String(parametros.valorSpin));
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }, []);

  useEffect(() => {
    void carregar(null);
    void carregarParametros();
  }, [carregar, carregarParametros]);

  const comparar = useCallback(
    (a: FinancasJogoResumo, b: FinancasJogoResumo, campo: CampoFinancas) =>
      campo === 'lucro' ? a.lucro - b.lucro : a.data.localeCompare(b.data),
    [],
  );

  const jogos = dados?.jogos ?? [];
  const visiveis = useBusca(jogos, busca, textosDoJogo);
  const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<FinancasJogoResumo, CampoFinancas>(
    visiveis,
    comparar,
    'data',
    desempatar,
  );
  const totais = dados?.totais;

  async function salvarParametros(event: FormEvent) {
    event.preventDefault();
    setSalvando(true);

    try {
      await atualizarParametrosFinanceiros({
        valorParticipante: Number(valorParticipante),
        valorVan: Number(valorVan),
        valorSpin: Number(valorSpin),
      });
      setAviso('Valores salvos. Vale para os próximos jogos.');
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setSalvando(false);
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Finanças" subtitulo={ano === null ? 'História toda' : `Ano ${ano}`}>
        <button
          type="button"
          disabled={carregando}
          onClick={() => {
            void carregar(ano);
            void carregarParametros();
          }}
        >
          Atualizar
        </button>
      </CabecalhoPagina>

      {erro && <p className="erro">{erro}</p>}
      {aviso && <p className="aviso">{aviso}</p>}

      <div className="anos" role="group" aria-label="Período">
        <button
          type="button"
          className={ano === null ? 'ativo' : undefined}
          aria-pressed={ano === null}
          onClick={() => void carregar(null)}
        >
          Tudo
        </button>
        {(dados?.anos ?? []).map((a) => (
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

      {carregando && !dados ? (
        <p className="carregando">Carregando…</p>
      ) : (
        totais && (
          <>
            <div className="kpis">
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.receita)}</span>
                <span className="kpi-rotulo">Receita</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.custoFixo)}</span>
                <span className="kpi-rotulo">Custo fixo</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.custosVariaveis)}</span>
                <span className="kpi-rotulo">Custos variáveis</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarMoeda(totais.lucro)}</span>
                <span className="kpi-rotulo">Lucro</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">{formatarPercentual(totais.margemPercentual)}</span>
                <span className="kpi-rotulo">Margem</span>
              </div>
              <div className="kpi">
                <span className="kpi-valor">
                  {totais.lucroMedioPorVeiculo === null
                    ? '—'
                    : formatarMoeda(totais.lucroMedioPorVeiculo)}
                </span>
                <span className="kpi-rotulo">Lucro médio por veículo</span>
              </div>
            </div>

            <p className="vazio">
              {totais.jogos} jogo(s) · {totais.jogosFinalizados} finalizado(s) · {totais.vans} van(s) ·{' '}
              {totais.spins} spin(s) · {totais.creditosUsados} crédito(s) usado(s) · {totais.creditosEmAberto} em
              aberto
            </p>

            <CampoBusca
              valor={busca}
              onChange={setBusca}
              placeholder="Pesquisar por adversário ou competição"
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
                  <th>Adversário</th>
                  <CabecalhoOrdenavel
                    label="Data"
                    campo="data"
                    campoAtivo={campo}
                    direcao={direcao}
                    onOrdenar={ordenarPor}
                  />
                  <th>Status</th>
                  <th>Vans</th>
                  <th>Spins</th>
                  <th>Receita</th>
                  <th>Custo fixo</th>
                  <th>Variáveis</th>
                  <CabecalhoOrdenavel
                    label="Lucro"
                    campo="lucro"
                    campoAtivo={campo}
                    direcao={direcao}
                    onOrdenar={ordenarPor}
                  />
                  <th>Ações</th>
                </tr>
              </thead>
              <tbody>
                {ordenados.length === 0 && (
                  <tr>
                    <td colSpan={11} className="vazio">
                      {jogos.length === 0
                        ? 'Nenhum jogo no período.'
                        : `Nenhum resultado para "${busca.trim()}".`}
                    </td>
                  </tr>
                )}

                {ordenados.map((jogo) => (
                  <tr key={jogo.jogoId}>
                    <td data-label="Código">
                      <span className="selo selo-rota">{jogo.competicaoCodigo}</span>
                    </td>
                    <td data-label="Adversário">{jogo.adversarioNome}</td>
                    <td data-label="Data">{formatarData(jogo.data)}</td>
                    <td data-label="Status">
                      {jogo.finalizado ? (
                        <span className="selo selo-finalizado">Finalizado</span>
                      ) : (
                        <span className="selo selo-pago">Em aberto</span>
                      )}
                    </td>
                    <td data-label="Vans">{jogo.vans}</td>
                    <td data-label="Spins">{jogo.spins}</td>
                    <td data-label="Receita">{formatarMoeda(jogo.receita)}</td>
                    <td data-label="Custo fixo">{formatarMoeda(jogo.custoFixo)}</td>
                    <td data-label="Variáveis">{formatarMoeda(jogo.custosVariaveis)}</td>
                    <td data-label="Lucro">{formatarMoeda(jogo.lucro)}</td>
                    <td className="td-acoes">
                      <div className="acoes">
                        <Link className="botao-link" to={`/jogos/${jogo.jogoId}/financas`}>
                          Financeiro
                        </Link>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </TabelaRolavel>
          </>
        )
      )}

      <PainelCartao titulo="Valores vigentes" icone="financas">
        <form className="formulario" onSubmit={(event) => void salvarParametros(event)}>
          <label>
            Valor por participante (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valorParticipante}
              onChange={(event) => setValorParticipante(event.target.value)}
              required
            />
          </label>

          <label>
            Custo da van (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valorVan}
              onChange={(event) => setValorVan(event.target.value)}
              required
            />
          </label>

          <label>
            Custo do spin (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valorSpin}
              onChange={(event) => setValorSpin(event.target.value)}
              required
            />
          </label>

          <div className="acoes">
            <button type="submit" disabled={salvando}>
              {salvando ? 'Salvando…' : 'Salvar valores'}
            </button>
          </div>

          <p className="vazio">Mudar os valores não altera jogos já criados.</p>
        </form>
      </PainelCartao>
    </section>
  );
}
