using NUnit.Framework;

// All tests share one database and one running site, so they run one after another.
[assembly: LevelOfParallelism(1)]
