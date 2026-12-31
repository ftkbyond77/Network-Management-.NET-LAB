using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Options;
using NetworkManagement.API.Extensions;

namespace NetworkManagement.API.Security;

/// <summary>
/// ASP.NET keeps its keys in the database: they protect sessions and two-factor
/// secrets. Here they are encrypted with a secret that is not in the database,
/// so a stolen copy of the database is not enough. AES-GCM also detects changes.
/// </summary>
public class KeyEncryptor(IOptions<PlatformAuthenticationOptions> options) : IXmlEncryptor
{
    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        var plain = Encoding.UTF8.GetBytes(plaintextElement.ToString(SaveOptions.DisableFormatting));
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var tag = new byte[AesGcm.TagByteSizes.MaxSize];
        var cipher = new byte[plain.Length];

        using var aes = new AesGcm(DeriveKey(options.Value.DataEncryptionKey), tag.Length);
        aes.Encrypt(nonce, plain, cipher, tag);

        return new EncryptedXmlInfo(
            new XElement("encryptedKey", new XAttribute("algorithm", "AES-256-GCM"),
                new XElement("nonce", Convert.ToBase64String(nonce)),
                new XElement("tag", Convert.ToBase64String(tag)),
                new XElement("value", Convert.ToBase64String(cipher))),
            typeof(KeyDecryptor));
    }

    /// <summary>One secret can serve several purposes; the label keeps their keys apart.</summary>
    internal static byte[] DeriveKey(string secret) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret), 32, info: "netmgmt data protection keys"u8.ToArray());
}

/// <summary>ASP.NET creates this itself and passes the services.</summary>
public class KeyDecryptor(IServiceProvider services) : IXmlDecryptor
{
    public XElement Decrypt(XElement encryptedElement)
    {
        var secret = services.GetRequiredService<IOptions<PlatformAuthenticationOptions>>().Value.DataEncryptionKey;
        var cipher = Read("value");
        var tag = Read("tag");
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(KeyEncryptor.DeriveKey(secret), tag.Length);
        aes.Decrypt(Read("nonce"), cipher, tag, plain);
        return XElement.Parse(Encoding.UTF8.GetString(plain));

        byte[] Read(string name) => Convert.FromBase64String(encryptedElement.Element(name)!.Value);
    }
}
