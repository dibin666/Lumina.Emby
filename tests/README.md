# Regression tests

```bash
dotnet run --project tests/Lumina.Emby.RegressionTests -c Release
node --test tests/lumina-client.test.cjs
```

The .NET tests use a local mock LLM server; no external API credentials or Emby server are needed. The client tests run real DOM/layout code in headless Chromium. Set `CHROMIUM_PATH` if Chromium is not installed at `/usr/bin/chromium`.

Coverage includes background handoff and completion, live batch/line progress, queued cancellation, duplicate-job locking, manual-selector postbacks, unsaved field preservation, and dropdown stability during progress/resize updates.
