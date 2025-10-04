using System;
using OtpNet;

namespace SeaBattle.Utils
{
    public static class TwoFactorAuthenticator
    {
        public static string GenerateSecretKey()
        {
            var key = KeyGeneration.GenerateRandomKey(20);
            return Base32Encoding.ToString(key);
        }

        public static bool VerifyCode(string secretKey, string code)
        {
            try
            {
                var bytes = Base32Encoding.ToBytes(secretKey);
                var totp = new Totp(bytes);
                return totp.VerifyTotp(
                    code,
                    out _,
                    new VerificationWindow(previous: 1, future: 1)
                );
            }
            catch
            {
                return false;
            }
        }
    }
}