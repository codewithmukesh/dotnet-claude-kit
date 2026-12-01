// One PostgreSQL container and one API for the whole test assembly; each test resets the data.
[assembly: AssemblyFixture(typeof(ApiFixture))]

// Tests in this assembly share that database, so they run one at a time: a reset in one test class
// would otherwise wipe another class's data mid-test. Test assemblies still run in parallel, each with its own container.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
