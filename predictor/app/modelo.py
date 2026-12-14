"""Modelo determinístico de previsão de demanda (jogo × rota)."""

from __future__ import annotations

import math
from dataclasses import dataclass
from datetime import date

import numpy as np
from sklearn.linear_model import LinearRegression

MINIMO_OBSERVACOES = 20
JANELA_MEDIA_MOVEL = 4
SUAVIZACAO = 5.0
ROTAS = ("Quitandinha", "Bingen")


@dataclass(frozen=True)
class Observacao:
    data: str            # "YYYY-MM-DD"
    horario_saida: str   # "HH:MM"
    adversario_id: str
    competicao_id: str
    rota: str            # "Quitandinha" | "Bingen"
    embarcados: int


@dataclass(frozen=True)
class Alvo:
    data: str
    horario_saida: str
    adversario_id: str
    competicao_id: str


def _hora_em_horas(horario: str) -> float:
    horas, minutos = horario.split(":")
    return int(horas) + int(minutos) / 60.0


def _fim_de_semana(data: str) -> float:
    ano, mes, dia = (int(parte) for parte in data.split("-"))
    return 1.0 if date(ano, mes, dia).weekday() >= 5 else 0.0


def _arredondar(valor: float) -> int:
    """Meio para longe do zero (equivale ao MidpointRounding.AwayFromZero do C#)."""
    return math.floor(valor + 0.5) if valor >= 0 else math.ceil(valor - 0.5)


def _atratividade(observacoes, chave, valor_alvo, data_limite: str) -> float:
    anteriores = [o for o in observacoes if o.data < data_limite]

    if not anteriores:
        return 0.0

    media_geral = sum(o.embarcados for o in anteriores) / len(anteriores)
    do_mesmo = [o for o in anteriores if chave(o) == valor_alvo]

    if not do_mesmo:
        return media_geral

    media = sum(o.embarcados for o in do_mesmo) / len(do_mesmo)
    n = len(do_mesmo)
    return (n * media + SUAVIZACAO * media_geral) / (n + SUAVIZACAO)


def _features(observacoes, data, horario_saida, adversario_id, competicao_id, rota) -> list[float]:
    return [
        1.0,
        _fim_de_semana(data),
        _hora_em_horas(horario_saida),
        _atratividade(observacoes, lambda o: o.adversario_id, adversario_id, data),
        _atratividade(observacoes, lambda o: o.competicao_id, competicao_id, data),
        1.0 if rota == "Bingen" else 0.0,
    ]


def _rota_sem_previsao(rota: str) -> dict:
    return {"rota": rota, "previsto": None, "faixa_min": None, "faixa_max": None}


def _faixa(rota: str, previsto: int, erro: int) -> dict:
    return {
        "rota": rota,
        "previsto": previsto,
        "faixa_min": max(0, previsto - erro),
        "faixa_max": previsto + erro,
    }


def _tentar_regressao(observacoes, alvo: Alvo):
    linhas = [
        _features(observacoes, o.data, o.horario_saida, o.adversario_id, o.competicao_id, o.rota)
        for o in observacoes
    ]
    x = np.array(linhas, dtype=float)
    y = np.array([o.embarcados for o in observacoes], dtype=float)

    if np.linalg.matrix_rank(x) < x.shape[1]:
        return None

    regressao = LinearRegression(fit_intercept=False)
    regressao.fit(x, y)

    ajustados = regressao.predict(x)
    erro = max(1, _arredondar(float(np.mean(np.abs(y - ajustados)))))

    rotas = []
    for rota in ROTAS:
        features_alvo = _features(
            observacoes, alvo.data, alvo.horario_saida, alvo.adversario_id, alvo.competicao_id, rota
        )
        bruto = float(regressao.predict(np.array([features_alvo], dtype=float))[0])
        rotas.append(_faixa(rota, max(0, _arredondar(bruto)), erro))

    return {"metodo": "regressao", "rotas": rotas}


def _media_movel_da_rota(observacoes, rota: str) -> dict:
    da_rota = [o for o in observacoes if o.rota == rota]

    if not da_rota:
        return _rota_sem_previsao(rota)

    da_rota = sorted(da_rota, key=lambda o: o.data)  # estável: preserva a ordem recebida nos empates
    janela = da_rota[-JANELA_MEDIA_MOVEL:]
    valores = [o.embarcados for o in janela]
    media = sum(valores) / len(valores)
    erro = max(1, _arredondar(sum(abs(v - media) for v in valores) / len(valores)))

    return _faixa(rota, _arredondar(media), erro)


def prever(observacoes: list[Observacao], alvo: Alvo) -> dict:
    ordenadas = sorted(observacoes, key=lambda o: o.data)

    if not ordenadas:
        return {"metodo": "sem-historico", "rotas": [_rota_sem_previsao(rota) for rota in ROTAS]}

    if len(ordenadas) >= MINIMO_OBSERVACOES:
        por_regressao = _tentar_regressao(ordenadas, alvo)

        if por_regressao is not None:
            return por_regressao

    return {"metodo": "media-movel", "rotas": [_media_movel_da_rota(ordenadas, rota) for rota in ROTAS]}
