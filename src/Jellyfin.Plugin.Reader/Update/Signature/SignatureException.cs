/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:22.133741
+ Revised: 	2026/11/30 22:11:22.133741
*/

using System;

namespace Jellyfin.Plugin.Reader.Update.Signature;

/// <summary>Why a key or a signature was refused.</summary>
public enum SignatureProblem
{
    /// <summary>The text isn't a prehashed minisign signature or key.</summary>
    Unreadable,

    /// <summary>A well-formed signature by no trusted key.</summary>
    NotSigned,

    /// <summary>Signed, but the statement is for another version, file or hash.</summary>
    WrongStatement,

    /// <summary>The statement holds but the file signature isn't for these bytes.</summary>
    NotForThisFile,
}

/// <summary>A refused key or signature, with a plain reason.</summary>
public class SignatureException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="SignatureException"/> class.</summary>
    public SignatureException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SignatureException"/> class.</summary>
    /// <param name="message">The reason.</param>
    public SignatureException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SignatureException"/> class.</summary>
    /// <param name="message">The reason.</param>
    /// <param name="innerException">The cause.</param>
    public SignatureException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SignatureException"/> class.</summary>
    /// <param name="problem">What went wrong.</param>
    /// <param name="message">The reason.</param>
    public SignatureException(SignatureProblem problem, string message)
        : base(message)
    {
        Problem = problem;
    }

    /// <summary>Gets what went wrong.</summary>
    public SignatureProblem Problem { get; }
}
