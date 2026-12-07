namespace PaulaSouza.Models;

// Solicitação de visita enviada pelo comprador e visível no painel administrativo.
public record Appointment(string PropertyCode, string PropertyTitle, string Name, string Email, string Phone, DateTime Date, string Time, DateTime CreatedAt);
