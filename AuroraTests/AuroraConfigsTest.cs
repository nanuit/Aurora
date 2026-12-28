using Aurora.Configs;

namespace AuroraUnitTests
{    
    public class AuroraConfigsTest
    {
        public class TestSettings
        {
            public string? StringParameter { get; set;  }
            public bool BoolParameter { get; set; }
            public string[]? StringArrayParam { get; set; }
        }
        [Test]
        public void TestPortableConfig()
        {
            string fileName = $"ConfigTest_{Guid.NewGuid():N}.json";
            string expectedPath = Path.Combine(AppContext.BaseDirectory, fileName);
            try
            {
                var setting = new ConfigJson<TestSettings>(ConfigType.Executeable, "ConfigTest", fileName);
                Assert.That(setting.ConfigFilePath, Is.EqualTo(expectedPath));

                setting.Load();
                Assert.That(setting.Configuration, Is.Not.Null, "Load without a file has to create a default configuration");
                Assert.That(setting.Configuration.StringParameter, Is.Null);

                setting.Configuration.BoolParameter = true;
                setting.Configuration.StringArrayParam = new[] {"eins", "zwei", "drei"};
                setting.Configuration.StringParameter = "stringParam";
                setting.Save();
                Assert.That(expectedPath, Does.Exist);

                var reloaded = new ConfigJson<TestSettings>(ConfigType.Executeable, "ConfigTest", fileName).Load();
                Assert.Multiple(() =>
                {
                    Assert.That(reloaded.BoolParameter, Is.True);
                    Assert.That(reloaded.StringArrayParam, Is.EqualTo(new[] {"eins", "zwei", "drei"}));
                    Assert.That(reloaded.StringParameter, Is.EqualTo("stringParam"));
                });
            }
            finally
            {
                File.Delete(expectedPath);
            }
        }
    }
}
