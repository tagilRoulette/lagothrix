# lagothrix
### Пререквизиты
Для запуска ИИ-оценки необходима модель, совместимая с интерфейсом OpenAI API. В проект Logic нужно добавить следующие секреты:
- Название модели
- API ключ модели

```sh
dotnet user-secrets set "EstimiatorAIModel" "MyModel" --project "Logic"
dotnet user-secrets set "EstimatorApiKey" "1234-secret" --project "Logic"
```

Также в файле `Api/appsettings.json` в `EstimationModelInfo.EndpointUri` следует добавить эндпоинт провайдера вашей модели ИИ.
