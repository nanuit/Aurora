using Aurora.Crypt;

namespace AuroraUnitTests
{
    public class AuroraCrypt
    {
        [Test]
        public void TestDeEncrypt()
        {
            string originalString = "dummygummi20";
            string key = "myapp";
            string encoded = Encryption.Encrypt(originalString, key);
            Assert.That(encoded, Is.Not.Empty.And.Not.Contains(originalString));
            Assert.That(Encryption.Encrypt(originalString, key), Is.Not.EqualTo(encoded), "every encryption has to use a new salt");

            Assert.That(Encryption.Decrypt(encoded, key), Is.EqualTo(originalString));
        }
        /// <summary>
        /// Ensures that text encrypted by former versions stays readable. Key and text are dummy values.
        /// </summary>
        [Test]
        public void TestDecrypt()
        {
            string key = "AuroraUnitTestKey";
            string encoded = "2wnnvSIubN5EzgH6avj5PKuhgQIYXLNwb86yhmbs5taqoHebSB4qYEm49syPcrJnA1zWHuhuvuuGzv3wUjwrVg==";

            Assert.That(Encryption.Decrypt(encoded, key), Is.EqualTo("AuroraDummyText"));
        }

        [Test]
        public void TestRijndaelCompatible()
        {
            const string text = "AuroraDummyText";
            const string key = "AuroraUnitTestKey";
            Assert.That(RijndaelCrypt.Decrypt(RijndaelCrypt.Encrypt(text, key), key), Is.EqualTo(text));
            Assert.That(Encryption.Decrypt(RijndaelCrypt.Encrypt(text, key), key), Is.EqualTo(text));
            Assert.That(RijndaelCrypt.Decrypt(Encryption.Encrypt(text, key), key), Is.EqualTo(text));
        }

        /// <summary>
        /// Parallel calls with different keys must not influence each other
        /// </summary>
        [Test]
        public void TestParallel([Values] bool rijndael)
        {
            Parallel.For(0, 500, i =>
            {
                string text = $"text {i}";
                string key = $"key {i}";
                string decoded = rijndael
                    ? RijndaelCrypt.Decrypt(RijndaelCrypt.Encrypt(text, key), key)
                    : Encryption.Decrypt(Encryption.Encrypt(text, key), key);
                if (decoded != text)
                    throw new InvalidOperationException($"{text} decoded to {decoded}");
            });
        }
    }
}
