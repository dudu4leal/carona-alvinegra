FROM python:3.12-slim

WORKDIR /app

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

COPY predictor/requirements.txt ./
RUN pip install --no-cache-dir -r requirements.txt

COPY predictor/app ./app
COPY predictor/tests ./tests
COPY predictor/pytest.ini ./pytest.ini

EXPOSE 8000

CMD ["sh", "-c", "uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8000}"]
