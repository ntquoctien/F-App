using System;
using Meowdoku.Generation.Parity;

var folder = args.Length > 0 ? args[0] : "tests/Fixtures/PortableParity";
var errors = ParityCorpus.Verify(folder);
PortableIntegrationChecks.VerifyPlans(folder);
PortableIntegrationChecks.VerifyInputs();
PortableIntegrationChecks.VerifyQuality(folder);
Console.WriteLine("Passed: 6 Fixed/Weighted plans, 8 ordered input replays, 700 exact quality samples.");
foreach (var error in errors) Console.Error.WriteLine(error);
Console.WriteLine($"Generator parity: 78 cases (56 size/tier/seed successes), {errors.Count} mismatches.");
return errors.Count == 0 ? 0 : 1;
