using System;
using System.Collections.Generic;
using System.Text;
using NovReader.Services.Legado;
using NovReader.Tests;

namespace NovReader.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            if (args.Length == 1 && args[0] == "--live-novreader") return LiveReading.VerifyAsync().GetAwaiter().GetResult();
            if (args.Length == 1 && args[0] == "--public-source") return LiveReading.CheckSourceAsync().GetAwaiter().GetResult();
            var tests = new List<TestCase>();
            tests.AddRange(LegadoRuleTests.Cases());
            tests.AddRange(LegadoEngineTests.Cases());
            tests.AddRange(MegaPrivacyTests.Cases());
            return TestSuite.Run(tests);
        }
    }
}
