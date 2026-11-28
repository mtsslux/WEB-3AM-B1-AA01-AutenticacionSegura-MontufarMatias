using Microsoft.AspNetCore.Identity;

namespace AutoTechSeguridad.Negocio.Servicios;

internal static class IdentityErrorTranslator
{
    public static IReadOnlyList<string> Traducir(IEnumerable<IdentityError> errores)
    {
        return errores.Select(TraducirError).Distinct().ToList();
    }

    private static string TraducirError(IdentityError error) => error.Code switch
    {
        "DuplicateEmail" or "DuplicateUserName" => "Ya existe una cuenta registrada con ese correo electrónico.",
        "InvalidEmail" => "El formato del correo electrónico no es válido.",
        "PasswordTooShort" => "La contraseña debe tener al menos 8 caracteres.",
        "PasswordRequiresNonAlphanumeric" => "La contraseña debe incluir al menos un carácter especial (por ejemplo: @, #, $, !, *).",
        "PasswordRequiresDigit" => "La contraseña debe incluir al menos un número.",
        "PasswordRequiresLower" => "La contraseña debe incluir al menos una letra minúscula.",
        "PasswordRequiresUpper" => "La contraseña debe incluir al menos una letra mayúscula.",
        "PasswordRequiresUniqueChars" => "La contraseña debe incluir caracteres distintos.",
        "PasswordMismatch" => "La contraseña actual ingresada es incorrecta.",
        "InvalidToken" => "El enlace o token de recuperación es inválido, expiró o ya fue utilizado.",
        _ => error.Description
    };
}
