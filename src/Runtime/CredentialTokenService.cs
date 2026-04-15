using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;


namespace AiteProfiles.Runtime;

public sealed partial class CredentialTokenService(ILogger<CredentialTokenService> logger) : ITokenService
{
    private const uint CredTypeGeneric = 1;
    private const uint CredPersistEnterprise = 3;

    public string? ReadToken(string targetName)
    {
        try
        {
            if (!CredRead(targetName, CredTypeGeneric, 0, out var credentialPtr))
            {
                return null;
            }

            try
            {
                NativeCredential credential;
                unsafe
                {
                    credential = *(NativeCredential*)credentialPtr;
                }

                if (credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0)
                {
                    return null;
                }

                var blob = new byte[credential.CredentialBlobSize];
                Marshal.Copy(credential.CredentialBlob, blob, 0, blob.Length);
                var token = Encoding.Unicode.GetString(blob).TrimEnd('\0').Trim();
                return string.IsNullOrWhiteSpace(token) ? null : token;
            }
            finally
            {
                CredFree(credentialPtr);
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Cannot read API token from Credential Manager");
            return null;
        }
    }

    public bool WriteToken(string targetName, string token, string appName)
    {
        var targetPtr = IntPtr.Zero;
        var userPtr = IntPtr.Zero;
        var commentPtr = IntPtr.Zero;
        var blobPtr = IntPtr.Zero;

        try
        {
            var blob = Encoding.Unicode.GetBytes(token ?? string.Empty);
            targetPtr = Marshal.StringToHGlobalUni(targetName);
            userPtr = Marshal.StringToHGlobalUni(appName);
            commentPtr = Marshal.StringToHGlobalUni("n8n integration token for AiteProfiles");
            blobPtr = Marshal.AllocHGlobal(blob.Length);
            Marshal.Copy(blob, 0, blobPtr, blob.Length);

            var credential = new NativeCredential
            {
                Type = CredTypeGeneric,
                TargetName = targetPtr,
                UserName = userPtr,
                Comment = commentPtr,
                CredentialBlob = blobPtr,
                CredentialBlobSize = (uint)blob.Length,
                Persist = CredPersistEnterprise,
                AttributeCount = 0,
                Attributes = IntPtr.Zero,
                TargetAlias = IntPtr.Zero,
                Flags = 0,
            };

            if (!CredWrite(ref credential, 0))
            {
                logger.LogWarning("Cannot save API token to Credential Manager (Win32 error {ErrorCode})", Marshal.GetLastWin32Error());
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cannot save API token to Credential Manager");
            return false;
        }
        finally
        {
            FreeHGlobal(blobPtr);
            FreeHGlobal(commentPtr);
            FreeHGlobal(userPtr);
            FreeHGlobal(targetPtr);
        }
    }

    public static string? ReadLegacyFileToken(string tokenFilePath)
    {
        try
        {
            if (File.Exists(tokenFilePath))
            {
                var token = File.ReadAllText(tokenFilePath, Encoding.UTF8).Trim();
                return string.IsNullOrWhiteSpace(token) ? null : token;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Token file read failed: {ex.GetType().Name}");
        }

        return null;
    }

    public void DeleteLegacyFile(string tokenFilePath)
    {
        try
        {
            if (File.Exists(tokenFilePath))
            {
                File.Delete(tokenFilePath);
                logger.LogInformation("Migrated legacy API token file to Windows Credential Manager and removed {TokenFile}", tokenFilePath);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cannot remove legacy api_token.txt after migration");
        }
    }

    public string LoadOrCreateApiToken(string appDataDir, string tokenFilePath, string targetName, string appName)
    {
        var token = ReadToken(targetName);
        if (!string.IsNullOrWhiteSpace(token))
        {
            return token;
        }

        var legacyToken = ReadLegacyFileToken(tokenFilePath);
        if (!string.IsNullOrWhiteSpace(legacyToken))
        {
            if (WriteToken(targetName, legacyToken, appName))
            {
                DeleteLegacyFile(tokenFilePath);
            }

            return legacyToken;
        }

        token = Guid.NewGuid().ToString();
        Directory.CreateDirectory(appDataDir);
        if (WriteToken(targetName, token, appName))
        {
            logger.LogInformation("n8n API token saved to Windows Credential Manager under {TargetName}", targetName);
        }
        else
        {
            logger.LogWarning("Falling back to in-memory API token for this session because Credential Manager is unavailable");
        }

        return token;
    }

    private static void FreeHGlobal(IntPtr ptr)
    {
        if (ptr != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeCredential
    {
        public uint Flags;
        public uint Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [DllImport("Advapi32.dll", EntryPoint = "CredReadW", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string targetName, uint type, uint flags, out IntPtr credentialPtr);

    [DllImport("Advapi32.dll", EntryPoint = "CredWriteW", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWrite(ref NativeCredential userCredential, uint flags);

    [DllImport("Advapi32.dll")]
    private static extern void CredFree(IntPtr credentialPtr);
}
