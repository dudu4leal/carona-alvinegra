from app.modelo import Alvo, Observacao, _arredondar, prever

ALVO_PADRAO = Alvo(
    data="2026-03-04",
    horario_saida="17:00",
    adversario_id="adv-1",
    competicao_id="comp-1",
)

ROTAS = ("Quitandinha", "Bingen")

# 12 jogos (24 observações) com dia da semana, horário, adversário e competição variados.
JOGOS_VARIADOS = [
    ("2026-01-03", "08:00", "adv-1", "comp-1"),  # sábado
    ("2026-01-07", "12:00", "adv-2", "comp-2"),  # quarta
    ("2026-01-10", "16:00", "adv-1", "comp-2"),  # sábado
    ("2026-01-14", "17:00", "adv-2", "comp-1"),  # quarta
    ("2026-01-17", "08:00", "adv-1", "comp-1"),  # sábado
    ("2026-01-21", "12:00", "adv-2", "comp-2"),  # quarta
    ("2026-01-24", "16:00", "adv-1", "comp-2"),  # sábado
    ("2026-01-28", "17:00", "adv-2", "comp-1"),  # quarta
    ("2026-01-31", "08:00", "adv-1", "comp-1"),  # sábado
    ("2026-02-04", "12:00", "adv-2", "comp-2"),  # quarta
    ("2026-02-07", "16:00", "adv-1", "comp-2"),  # sábado
    ("2026-02-11", "17:00", "adv-2", "comp-1"),  # quarta
]


def _obs(data, rota, embarcados, horario="17:00", adversario="adv-1", competicao="comp-1"):
    return Observacao(
        data=data,
        horario_saida=horario,
        adversario_id=adversario,
        competicao_id=competicao,
        rota=rota,
        embarcados=embarcados,
    )


def _observacoes_regressao():
    """21 observações com y = 10 + 5·rotaBingen e features (posto) completas.

    Os jogos de `adv-1` têm as duas rotas e os de `adv-2` só Quitandinha: é essa
    assimetria que faz a atratividade do adversário diferir da atratividade da
    competição (com as duas rotas em todo jogo, as duas colunas colapsam).
    """
    both = ROTAS
    somente_quitandinha = ("Quitandinha",)
    jogos = [
        ("2026-01-03", "08:00", "adv-1", "comp-1", both),                # sábado
        ("2026-01-07", "12:00", "adv-2", "comp-2", somente_quitandinha),  # quarta
        ("2026-01-10", "16:00", "adv-1", "comp-2", both),                # sábado
        ("2026-01-14", "17:00", "adv-2", "comp-1", somente_quitandinha),  # quarta
        ("2026-01-17", "08:00", "adv-1", "comp-1", both),                # sábado
        ("2026-01-21", "12:00", "adv-2", "comp-2", somente_quitandinha),  # quarta
        ("2026-01-24", "16:00", "adv-1", "comp-2", both),                # sábado
        ("2026-01-28", "17:00", "adv-2", "comp-1", somente_quitandinha),  # quarta
        ("2026-01-31", "08:00", "adv-1", "comp-1", both),                # sábado
        ("2026-02-04", "12:00", "adv-2", "comp-2", somente_quitandinha),  # quarta
        ("2026-02-07", "16:00", "adv-1", "comp-2", both),                # sábado
        ("2026-02-11", "17:00", "adv-2", "comp-1", somente_quitandinha),  # quarta
        ("2026-02-14", "08:00", "adv-1", "comp-1", both),                # sábado
        ("2026-02-18", "12:00", "adv-2", "comp-2", somente_quitandinha),  # quarta
    ]

    return [
        _obs(
            data,
            rota,
            10 if rota == "Quitandinha" else 15,
            horario=horario,
            adversario=adversario,
            competicao=competicao,
        )
        for data, horario, adversario, competicao, rotas in jogos
        for rota in rotas
    ]


def test_sem_historico():
    resultado = prever([], ALVO_PADRAO)

    assert resultado["metodo"] == "sem-historico"
    assert [r["rota"] for r in resultado["rotas"]] == ["Quitandinha", "Bingen"]
    assert all(
        r["previsto"] is None and r["faixa_min"] is None and r["faixa_max"] is None
        for r in resultado["rotas"]
    )


def test_media_movel_menos_de_20():
    observacoes = [
        _obs("2026-01-05", "Quitandinha", 10),
        _obs("2026-01-12", "Quitandinha", 12),
        _obs("2026-01-19", "Quitandinha", 14),
        _obs("2026-01-26", "Quitandinha", 16),
        _obs("2026-02-02", "Quitandinha", 30),
    ]

    resultado = prever(observacoes, ALVO_PADRAO)

    assert resultado["metodo"] == "media-movel"
    quitandinha = resultado["rotas"][0]
    assert quitandinha["rota"] == "Quitandinha"
    # janela das 4 últimas (12, 14, 16, 30): média 18; desvio médio absoluto 6
    assert quitandinha["previsto"] == 18
    assert quitandinha["faixa_min"] == 12
    assert quitandinha["faixa_max"] == 24


def test_media_movel_rota_sem_observacao_retorna_null():
    observacoes = [
        _obs("2026-01-05", "Quitandinha", 10),
        _obs("2026-01-12", "Quitandinha", 12),
    ]

    resultado = prever(observacoes, ALVO_PADRAO)

    assert resultado["metodo"] == "media-movel"
    bingen = resultado["rotas"][1]
    assert bingen["rota"] == "Bingen"
    assert bingen["previsto"] is None
    assert bingen["faixa_min"] is None
    assert bingen["faixa_max"] is None


def test_regressao_recupera_coeficientes():
    # y = 10 + 5 * rotaBingen (Quitandinha 10, Bingen 15) — ajuste exato, erro in-sample 0 → 1
    observacoes = _observacoes_regressao()

    resultado = prever(observacoes, ALVO_PADRAO)

    assert resultado["metodo"] == "regressao"
    quitandinha, bingen = resultado["rotas"]
    assert quitandinha["rota"] == "Quitandinha"
    assert quitandinha["previsto"] == 10
    assert quitandinha["faixa_min"] == 9
    assert quitandinha["faixa_max"] == 11
    assert bingen["rota"] == "Bingen"
    assert bingen["previsto"] == 15
    assert bingen["faixa_min"] == 14
    assert bingen["faixa_max"] == 16


def test_regressao_clampa_previsto_negativo():
    # y = 200 - 10 * horaSaida; o alvo às 23:59 prevê valor negativo → clampado em 0
    horarios = ["08:00", "09:00", "10:00", "11:00", "12:00", "13:00"] * 2
    jogos = [
        (data, horario, adversario, competicao)
        for (data, _horario, adversario, competicao), horario in zip(JOGOS_VARIADOS, horarios)
    ]
    observacoes = [
        _obs(
            data,
            rota,
            200 - 10 * int(horario.split(":")[0]),
            horario=horario,
            adversario=adversario,
            competicao=competicao,
        )
        for data, horario, adversario, competicao in jogos
        for rota in ROTAS
    ]
    alvo = Alvo(
        data="2026-03-04",
        horario_saida="23:59",
        adversario_id="adv-1",
        competicao_id="comp-1",
    )

    resultado = prever(observacoes, alvo)

    assert resultado["metodo"] == "regressao"
    assert [r["previsto"] for r in resultado["rotas"]] == [0, 0]
    assert resultado["rotas"][0]["faixa_min"] == 0


def test_matriz_singular_cai_para_media_movel():
    # 10 jogos (20 observações) todos na quarta e às 12:00 → colunas constantes → posto < 6
    datas = [
        "2026-01-07",
        "2026-01-14",
        "2026-01-21",
        "2026-01-28",
        "2026-02-04",
        "2026-02-11",
        "2026-02-18",
        "2026-02-25",
        "2026-03-04",
        "2026-03-11",
    ]
    jogos = [(data, "12:00", "adv-1", "comp-1") for data in datas]
    observacoes = [
        _obs(data, rota, 10 + indice, horario=horario, adversario=adversario, competicao=competicao)
        for indice, (data, horario, adversario, competicao) in enumerate(jogos)
        for rota in ROTAS
    ]

    resultado = prever(observacoes, ALVO_PADRAO)

    assert resultado["metodo"] == "media-movel"
    assert [r["rota"] for r in resultado["rotas"]] == ["Quitandinha", "Bingen"]


def test_arredondar_meio_para_longe_do_zero():
    assert _arredondar(2.5) == 3
    assert _arredondar(-2.5) == -3
    assert _arredondar(2.4) == 2
    assert _arredondar(-2.4) == -2


def test_determinismo():
    observacoes = _observacoes_regressao()

    assert prever(observacoes, ALVO_PADRAO) == prever(observacoes, ALVO_PADRAO)
