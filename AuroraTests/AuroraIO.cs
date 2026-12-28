using AuroraDirectory = Aurora.IO.Directory;

namespace AuroraUnitTests
{
    internal class AuroraIO
    {
        private string m_BaseDirectory = string.Empty;

        [SetUp]
        public void SetUp()
        {
            m_BaseDirectory = Path.Combine(Path.GetTempPath(), $"AuroraUnitTests_{Guid.NewGuid():N}");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_BaseDirectory))
                Directory.Delete(m_BaseDirectory, true);
        }

        [Test]
        public void TestDirectory()
        {
            string directory = Path.Combine(m_BaseDirectory, "dummy", "zut");
            Assert.That(AuroraDirectory.EnsureDirectory(directory), Is.True, "directory has to be created");
            Assert.That(directory, Does.Exist);
            Assert.That(AuroraDirectory.EnsureDirectory(directory), Is.False, "directory already exists");
        }

        [Test]
        public void TestEnsureDirectory()
        {
            string file = Path.Combine(m_BaseDirectory, "filedir", "file.txt");
            Assert.That(AuroraDirectory.EnsureFileDirectory(file), Is.True, "directory has to be created");
            Assert.That(Path.Combine(m_BaseDirectory, "filedir"), Does.Exist);
            Assert.That(file, Does.Not.Exist, "only the directory must be created");
            Assert.That(AuroraDirectory.EnsureFileDirectory(file), Is.False, "directory already exists");

            string subDirectory = Path.Combine(m_BaseDirectory, "subdir");
            Assert.That(AuroraDirectory.EnsureSubDirectory(m_BaseDirectory, "subdir"), Is.EqualTo(subDirectory));
            Assert.That(subDirectory, Does.Exist);
        }

        [Test]
        public void TestEnsureFileDirectoryWithoutDirectory()
        {
            Assert.That(() => AuroraDirectory.EnsureFileDirectory(@"c:\"), Throws.ArgumentNullException);
            Assert.That(() => AuroraDirectory.EnsureFileDirectory(null!), Throws.ArgumentNullException);
        }

        [Test]
        public void TestPathLinuxed()
        {
            Assert.That(Aurora.IO.PathLinuxed.Combine(@"c:\a", "b"), Is.EqualTo("c:/a/b"));
            Assert.That(Aurora.IO.PathLinuxed.Combine(@"c:\a", "b", "c"), Is.EqualTo("c:/a/b/c"));
            Assert.That(Aurora.IO.PathLinuxed.Combine(@"c:\a", "b", "c", "d"), Is.EqualTo("c:/a/b/c/d"));
            Assert.That(Aurora.IO.PathLinuxed.GetDirectoryName(@"c:\a\b.txt"), Is.EqualTo("c:/a"));
            Assert.That(Aurora.IO.PathLinuxed.GetDirectoryName(@"c:\"), Is.Null);
        }

#if !NET48
        // the receiver thread of Serial never ends and blocks unloading the test domain on .NET Framework
        [Test]
        public void TestSerialSendWithoutPort()
        {
            using ManualResetEventSlim received = new ManualResetEventSlim();
            string error = string.Empty;
            Aurora.IO.Serial serial = new Aurora.IO.Serial();
            serial.Error += text => { error = text; received.Set(); };

            serial.SendData("data");
            Assert.That(received.Wait(5000), Is.True, "error has to be reported");
            Assert.That(error, Does.Contain("not been opened"));
        }
#endif
    }
}
