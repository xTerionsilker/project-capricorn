namespace ProjectCapricorn.Tests;

// Интеграционные тесты с реальными побочными эффектами на живую систему
// (приоритет процесса, настоящий демон повышения прав, schtasks) помечены Trait "Category=Integration"
// и по умолчанию не выполняются: тесты возвращаются без проверок, а не падают.
// Запуск: $env:CAPRICORN_INTEGRATION_TESTS = "1" перед dotnet test; исключение из прогона: --filter "Category!=Integration".
internal static class IntegrationTestGate
{
    public static bool IsOptedIn => Environment.GetEnvironmentVariable("CAPRICORN_INTEGRATION_TESTS") == "1";
}
