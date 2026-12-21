// Usage (run on your own PC): dotnet run tools/MakeSuperAdminHash.cs -- <email> <password>
// Prints two lines to paste into src/Flowline.Core/Security/SuperAdmin.cs. Never commit the plain password.
using System.Security.Cryptography;
using System.Text;
if (args.Length != 2) { Console.Error.WriteLine("usage: <email> <password>"); return 1; }
var email = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(args[0].Trim().ToLowerInvariant())));
var salt = RandomNumberGenerator.GetBytes(16);
var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(args[1]), salt, 600_000, HashAlgorithmName.SHA256, 32);
Console.WriteLine($"EmailSha256  = \"{email}\"");
Console.WriteLine($"PasswordHash = \"pbkdf2$600000${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}\"");
return 0;
