using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>Cómo se pide cancelar una factura ya timbrada.</summary>
public interface ICancelRules
{
    /// <summary>La solicitud firmada con el sello de quien emitió la factura, que no se guarda.</summary>
    SignedFile Request(CancelOrder order, byte[] certificate, byte[] privateKey, string password, DateTime nowUtc);

    /// <summary>Con qué se pregunta en qué va una factura timbrada.</summary>
    string StatusQuery(string stampedFile);

    /// <summary>El último día que tiene el cliente para contestar.</summary>
    DateOnly AnswerBy(DateOnly requested);
}
