from fastapi import FastAPI
from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel

from .modelo import Alvo, Observacao, prever

app = FastAPI(title="Carona Alvinegra — Previsão de demanda")


class ModeloBase(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)


class ObservacaoEntrada(ModeloBase):
    data: str
    horario_saida: str
    adversario_id: str
    competicao_id: str
    rota: str
    embarcados: int


class AlvoEntrada(ModeloBase):
    data: str
    horario_saida: str
    adversario_id: str
    competicao_id: str


class PreverEntrada(ModeloBase):
    observacoes: list[ObservacaoEntrada]
    alvo: AlvoEntrada


class RotaSaida(ModeloBase):
    rota: str
    previsto: int | None
    faixa_min: int | None
    faixa_max: int | None


class PreverSaida(ModeloBase):
    metodo: str
    rotas: list[RotaSaida]


@app.get("/health")
def health():
    return {"status": "ok"}


@app.post("/prever", response_model=PreverSaida)
def prever_demanda(entrada: PreverEntrada) -> PreverSaida:
    observacoes = [Observacao(**o.model_dump()) for o in entrada.observacoes]
    alvo = Alvo(**entrada.alvo.model_dump())
    return PreverSaida(**prever(observacoes, alvo))
