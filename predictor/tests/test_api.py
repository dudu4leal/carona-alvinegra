from fastapi.testclient import TestClient

from app.main import app

cliente = TestClient(app)


def test_health():
    resposta = cliente.get("/health")

    assert resposta.status_code == 200
    assert resposta.json() == {"status": "ok"}


def test_prever_contrato_camel_case():
    corpo = {
        "observacoes": [
            {
                "data": "2026-01-07",
                "horarioSaida": "17:00",
                "adversarioId": "adv-1",
                "competicaoId": "comp-1",
                "rota": "Quitandinha",
                "embarcados": 12,
            },
            {
                "data": "2026-01-14",
                "horarioSaida": "17:00",
                "adversarioId": "adv-1",
                "competicaoId": "comp-1",
                "rota": "Bingen",
                "embarcados": 8,
            },
        ],
        "alvo": {
            "data": "2026-02-04",
            "horarioSaida": "17:00",
            "adversarioId": "adv-1",
            "competicaoId": "comp-1",
        },
    }

    resposta = cliente.post("/prever", json=corpo)

    assert resposta.status_code == 200
    dados = resposta.json()
    assert dados["metodo"] == "media-movel"
    assert [r["rota"] for r in dados["rotas"]] == ["Quitandinha", "Bingen"]
    for rota in dados["rotas"]:
        assert set(rota.keys()) == {"rota", "previsto", "faixaMin", "faixaMax"}
    assert dados["rotas"][0]["previsto"] == 12
    assert dados["rotas"][0]["faixaMin"] == 11
    assert dados["rotas"][0]["faixaMax"] == 13
    assert dados["rotas"][1]["previsto"] == 8
