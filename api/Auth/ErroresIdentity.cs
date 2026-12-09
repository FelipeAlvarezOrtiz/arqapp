using Microsoft.AspNetCore.Identity;

namespace ArqApp.Auth;

/// Mensajes de Identity en español (es-CL). Conserva el Code de cada error; solo cambia el texto que ve el usuario.
public sealed class ErroresIdentity : IdentityErrorDescriber
{
    private static IdentityError E(IdentityError e, string texto) { e.Description = texto; return e; }

    public override IdentityError DefaultError() => E(base.DefaultError(), "Ocurrió un error inesperado.");
    public override IdentityError ConcurrencyFailure() => E(base.ConcurrencyFailure(), "Otro usuario modificó la cuenta al mismo tiempo. Vuelve a intentarlo.");
    public override IdentityError PasswordMismatch() => E(base.PasswordMismatch(), "La contraseña no es correcta.");
    public override IdentityError InvalidToken() => E(base.InvalidToken(), "El código no es válido o ya venció.");
    public override IdentityError RecoveryCodeRedemptionFailed() => E(base.RecoveryCodeRedemptionFailed(), "No se pudo usar el código de recuperación.");
    public override IdentityError LoginAlreadyAssociated() => E(base.LoginAlreadyAssociated(), "Ya hay una cuenta asociada a ese inicio de sesión.");
    public override IdentityError InvalidUserName(string? userName) => E(base.InvalidUserName(userName), $"El nombre de usuario «{userName}» no es válido.");
    public override IdentityError InvalidEmail(string? email) => E(base.InvalidEmail(email), $"El correo «{email}» no es válido.");
    public override IdentityError DuplicateUserName(string userName) => E(base.DuplicateUserName(userName), $"Ya existe una cuenta con «{userName}».");
    public override IdentityError DuplicateEmail(string email) => E(base.DuplicateEmail(email), $"Ya existe una cuenta con el correo «{email}».");
    public override IdentityError InvalidRoleName(string? role) => E(base.InvalidRoleName(role), $"El rol «{role}» no es válido.");
    public override IdentityError DuplicateRoleName(string role) => E(base.DuplicateRoleName(role), $"El rol «{role}» ya existe.");
    public override IdentityError UserAlreadyHasPassword() => E(base.UserAlreadyHasPassword(), "La cuenta ya tiene contraseña.");
    public override IdentityError UserLockoutNotEnabled() => E(base.UserLockoutNotEnabled(), "El bloqueo no está habilitado para esta cuenta.");
    public override IdentityError UserAlreadyInRole(string role) => E(base.UserAlreadyInRole(role), $"La cuenta ya tiene el rol «{role}».");
    public override IdentityError UserNotInRole(string role) => E(base.UserNotInRole(role), $"La cuenta no tiene el rol «{role}».");
    public override IdentityError PasswordTooShort(int length) => E(base.PasswordTooShort(length), $"La contraseña debe tener al menos {length} caracteres.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => E(base.PasswordRequiresUniqueChars(uniqueChars), $"La contraseña debe tener al menos {uniqueChars} caracteres distintos.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => E(base.PasswordRequiresNonAlphanumeric(), "La contraseña debe tener al menos un símbolo (no letra ni número).");
    public override IdentityError PasswordRequiresDigit() => E(base.PasswordRequiresDigit(), "La contraseña debe tener al menos un número (0-9).");
    public override IdentityError PasswordRequiresLower() => E(base.PasswordRequiresLower(), "La contraseña debe tener al menos una minúscula (a-z).");
    public override IdentityError PasswordRequiresUpper() => E(base.PasswordRequiresUpper(), "La contraseña debe tener al menos una mayúscula (A-Z).");
}
