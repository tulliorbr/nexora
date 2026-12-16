using Nexora.TestKit;

// One PostgreSQL container per test run; tests run sequentially (xunit.runner.json) and reset data explicitly.
[assembly: AssemblyFixture(typeof(PostgresFixture))]
