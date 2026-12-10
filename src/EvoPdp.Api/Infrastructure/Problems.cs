using Microsoft.AspNetCore.Mvc;

namespace EvoPdp.Api.Infrastructure;

/// <summary>Maps stable error codes to ProblemDetails with Spanish messages.</summary>
public static class Problems
{
    private static readonly Dictionary<string, string> Messages = new(StringComparer.Ordinal)
    {
        ["invalid_credentials"] = "Correo o contraseña incorrectos.",
        ["locked_out"] = "La cuenta está bloqueada temporalmente por intentos fallidos. Intente más tarde.",
        ["invalid_code"] = "El código no es válido o ya expiró.",
        ["2fa_required"] = "Debe configurar la verificación en dos pasos antes de continuar.",
        ["forbidden"] = "No tiene permiso para esta acción.",
        ["not_found"] = "El registro no existe.",
        ["duplicate_code"] = "Ya existe un registro con ese código.",
        ["duplicate_email"] = "Ya existe un usuario con ese correo.",
        ["invalid_parent"] = "La unidad superior no es válida.",
        ["has_children"] = "La unidad tiene unidades dependientes; muévalas o archívelas primero.",
        ["weak_password"] = "La contraseña debe tener al menos 12 caracteres y no ser común.",
        ["unknown_role"] = "Uno de los roles no existe.",
        ["required"] = "Faltan campos obligatorios.",
        ["invalid_code_format"] = "El código solo admite letras, números, punto, guion y guion bajo.",
        ["invalid_unit_type"] = "Tipo de unidad no válido.",
        ["invalid_email"] = "Correo no válido.",
        ["csrf"] = "Solicitud rechazada por protección contra falsificación.",
    };

    public static ProblemDetails From(string? code, int status = StatusCodes.Status400BadRequest)
    {
        var key = code ?? "error";
        return new ProblemDetails
        {
            Status = status,
            Title = Messages.GetValueOrDefault(key, "No se pudo completar la operación."),
            Type = $"https://pdp.evowebec.com/errores/{key}",
            Extensions = { ["code"] = key },
        };
    }

    public static IResult Result(string? code, int status = StatusCodes.Status400BadRequest) =>
        TypedResults.Problem(From(code, status));
}
