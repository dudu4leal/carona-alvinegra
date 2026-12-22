import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import axios from 'axios';
import {
  apiErrorMessage,
  atualizarCustoJogo,
  criarCustoJogo,
  excluirCustoJogo,
  obterFinancasJogo,
} from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import { formatarMoeda, formatarPercentual } from '../lib/moeda';
import type { CustoJogo, FinancasJogo } from '../types';

function formatarData(valor: string): string {
  const [ano, mes, dia] = valor.slice(0, 10).split('-');
  return ano && mes && dia ? `${dia}/${mes}/${ano}` : valor;
}

export default function JogoFinancasPage() {
  const { id } = useParams<{ id: string }>();
  const [financas, setFinancas] = useState<FinancasJogo | null>(null);
  const [nome, setNome] = useState('');
  const [valor, setValor] = useState('');
  const [custoEmEdicao, setCustoEmEdicao] = useState<CustoJogo | null>(null);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    if (!id) {
      return;
    }

    setCarregando(true);

    try {
      setFinancas(await obterFinancasJogo(id));
      setErro('');
    } catch (error) {
      setErro(
        axios.isAxiosError(error) && error.response?.status === 404
          ? 'Jogo não encontrado.'
          : apiErrorMessage(error),
      );
    } finally {
      setCarregando(false);
    }
  }, [id]);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  function limparFormulario() {
    setNome('');
    setValor('');
    setCustoEmEdicao(null);
  }

  async function salvarCusto(event: FormEvent) {
    event.preventDefault();

    if (!id) {
      return;
    }

    const valorNumerico = Number(valor);

    if (Number.isNaN(valorNumerico)) {
      setErro('Informe um valor numérico.');
      return;
    }

    try {
      const body = { nome, valor: valorNumerico };

      if (custoEmEdicao) {
        await atualizarCustoJogo(id, custoEmEdicao.id, body);
      } else {
        await criarCustoJogo(id, body);
      }

      limparFormulario();
      setErro('');
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluirCusto(custo: CustoJogo) {
    if (!id || !window.confirm(`Excluir o custo "${custo.nome}"?`)) {
      return;
    }

    try {
      await excluirCustoJogo(id, custo.id);
      setErro('');
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (carregando && !financas) {
    return <p className="carregando">Carregando…</p>;
  }

  if (!financas) {
    return <p className="erro">{erro || 'Jogo não encontrado.'}</p>;
  }

  return (
    <section>
      <CabecalhoPagina
        titulo={`Financeiro — ${financas.adversarioNome}`}
        subtitulo={`${financas.competicaoCodigo} · ${formatarData(financas.data)}`}
      >
        <Link className="botao-link" to="/financas">
          Finanças
        </Link>
      </CabecalhoPagina>

      {financas.finalizado && (
        <>
          <p>
            <span className="selo selo-finalizado">Finalizado</span>
          </p>
          <p className="aviso">Jogo finalizado: os custos não podem ser alterados.</p>
        </>
      )}

      {erro && <p className="erro">{erro}</p>}

      <div className="kpis">
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.receita)}</span>
          <span className="kpi-rotulo">Receita</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.custoFixo)}</span>
          <span className="kpi-rotulo">Custo fixo</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.custosVariaveis)}</span>
          <span className="kpi-rotulo">Custos variáveis</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarMoeda(financas.lucro)}</span>
          <span className="kpi-rotulo">Lucro</span>
        </div>
        <div className="kpi">
          <span className="kpi-valor">{formatarPercentual(financas.margemPercentual)}</span>
          <span className="kpi-rotulo">Margem</span>
        </div>
      </div>

      <p className="vazio">
        {financas.participantesPagos} pago(s) · {financas.responsaveisIsentos} responsável(is) isento(s) ·{' '}
        {financas.pagantesComReceita} pagante(s) em dinheiro · {financas.pagantesComCredito} com crédito
      </p>

      <p className="vazio">
        {financas.vans} van(s) × {formatarMoeda(financas.valorVan)} + {financas.spins} spin(s) ×{' '}
        {formatarMoeda(financas.valorSpin)}
      </p>

      {financas.creditosUsados > 0 && (
        <p className="vazio">Créditos usados: {financas.creditosUsados}</p>
      )}

      {financas.creditosGerados > 0 && (
        <p className="vazio">Créditos gerados: {financas.creditosGerados}</p>
      )}

      {financas.receitaNaoAlocada > 0 && (
        <p className="aviso">
          Pagantes fora de veículo: {formatarMoeda(financas.receitaNaoAlocada)}
        </p>
      )}

      {financas.veiculos.length === 0 ? (
        <p className="vazio">Nenhum veículo alocado.</p>
      ) : (
        <ul className="fichas">
          {financas.veiculos.map((veiculo) => (
            <li key={veiculo.id} className="ficha">
              <div className="ficha-topo">
                <strong className="ficha-nome">
                  {veiculo.tipo === 'Van' ? `Van ${veiculo.numero}` : 'Spin'} · {veiculo.rota}
                </strong>
                <span className={veiculo.lucro >= 0 ? 'selo selo-pago' : 'selo selo-nao-pago'}>
                  {formatarMoeda(veiculo.lucro)}
                </span>
              </div>

              <p className="subtitulo">
                {veiculo.ocupacao} pessoa(s), {veiculo.pagantes} pagante(s)
                {veiculo.pagantesComCredito > 0 ? ` · ${veiculo.pagantesComCredito} com crédito` : ''}
                {veiculo.responsavel ? ` · responsável ${veiculo.responsavel}` : ''}
              </p>

              <div className="ficha-rodape">
                Receita {formatarMoeda(veiculo.receita)} · Custo {formatarMoeda(veiculo.custo)}
              </div>
            </li>
          ))}
        </ul>
      )}

      <h2>Custos variáveis</h2>

      <TabelaRolavel>
        <thead>
          <tr>
            <th>Nome</th>
            <th>Valor</th>
            {!financas.finalizado && <th>Ações</th>}
          </tr>
        </thead>
        <tbody>
          {financas.custos.length === 0 && (
            <tr>
              <td colSpan={financas.finalizado ? 2 : 3} className="vazio">
                Nenhum custo variável lançado.
              </td>
            </tr>
          )}

          {financas.custos.map((custo) => (
            <tr key={custo.id}>
              <td data-label="Nome">{custo.nome}</td>
              <td data-label="Valor">{formatarMoeda(custo.valor)}</td>
              {!financas.finalizado && (
                <td data-label="Ações">
                  <div className="acoes">
                    <button
                      type="button"
                      onClick={() => {
                        setNome(custo.nome);
                        setValor(String(custo.valor));
                        setCustoEmEdicao(custo);
                      }}
                    >
                      Editar
                    </button>
                    <button type="button" className="perigo" onClick={() => void excluirCusto(custo)}>
                      Excluir
                    </button>
                  </div>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </TabelaRolavel>

      {!financas.finalizado && (
        <form className="formulario" onSubmit={(event) => void salvarCusto(event)}>
          <label>
            Nome do custo
            <input value={nome} onChange={(event) => setNome(event.target.value)} required />
          </label>

          <label>
            Valor (R$)
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={valor}
              onChange={(event) => setValor(event.target.value)}
              required
            />
          </label>

          <div className="acoes">
            <button type="submit">{custoEmEdicao ? 'Salvar' : 'Adicionar custo'}</button>
            {custoEmEdicao && (
              <button type="button" onClick={limparFormulario}>
                Cancelar
              </button>
            )}
          </div>
        </form>
      )}
    </section>
  );
}
