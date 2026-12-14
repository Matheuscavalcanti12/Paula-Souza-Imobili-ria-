using System.Text.Json;
using Npgsql;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

public sealed class LeadStorage(NpgsqlDataSource dataSource)
{
    public IReadOnlyList<Lead> GetAll()
    {
        using var connection = dataSource.OpenConnection();
        using var command = new NpgsqlCommand("SELECT id::text,name,email,phone,source,property_code,property_title,message,status,notes,created_at_utc,updated_at_utc,revision FROM leads ORDER BY created_at_utc DESC", connection);
        using var reader = command.ExecuteReader();
        var result = new List<Lead>();
        while (reader.Read()) result.Add(new Lead { Id = reader.GetString(0), Name = reader.GetString(1), Email = reader.IsDBNull(2) ? "" : reader.GetString(2), Phone = reader.GetString(3), Source = reader.GetString(4), PropertyCode = reader.IsDBNull(5) ? "" : reader.GetString(5), PropertyTitle = reader.IsDBNull(6) ? "" : reader.GetString(6), Message = reader.IsDBNull(7) ? "" : reader.GetString(7), Status = reader.GetString(8), Notes = reader.IsDBNull(9) ? "" : reader.GetString(9), CreatedAt = reader.GetDateTime(10), UpdatedAt = reader.GetDateTime(11), Revision = reader.GetInt64(12) });
        return result;
    }

    public void Add(Lead lead)
    {
        using var connection = dataSource.OpenConnection();
        using var command = new NpgsqlCommand("INSERT INTO leads(id,name,email,phone,source,property_code,property_title,message,status,notes,created_at_utc,updated_at_utc,revision) VALUES (@id,@name,@email,@phone,@source,@code,@title,@message,@status,@notes,@created,@updated,@revision) ON CONFLICT (id) DO NOTHING", connection);
        command.Parameters.AddWithValue("id", Guid.Parse(lead.Id)); command.Parameters.AddWithValue("name", lead.Name); command.Parameters.AddWithValue("email", lead.Email); command.Parameters.AddWithValue("phone", lead.Phone); command.Parameters.AddWithValue("source", lead.Source); command.Parameters.AddWithValue("code", lead.PropertyCode); command.Parameters.AddWithValue("title", lead.PropertyTitle); command.Parameters.AddWithValue("message", lead.Message); command.Parameters.AddWithValue("status", lead.Status); command.Parameters.AddWithValue("notes", lead.Notes); command.Parameters.AddWithValue("created", lead.CreatedAt); command.Parameters.AddWithValue("updated", lead.UpdatedAt); command.Parameters.AddWithValue("revision", lead.Revision); command.ExecuteNonQuery();
    }

    public void UpdateStatus(string id, string status, string notes)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = new NpgsqlCommand("UPDATE leads SET status=@status,notes=@notes,updated_at_utc=CURRENT_TIMESTAMP,revision=revision+1 WHERE id=@id", connection, transaction);
        command.Parameters.AddWithValue("id", Guid.Parse(id)); command.Parameters.AddWithValue("status", status); command.Parameters.AddWithValue("notes", notes.Trim()); command.ExecuteNonQuery(); transaction.Commit();
    }
}

public sealed class AppointmentStorage(NpgsqlDataSource dataSource)
{
    public IReadOnlyList<Appointment> GetAll()
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("SELECT property_code,property_title,name,email,phone,appointment_date,appointment_time,created_at_utc FROM appointments ORDER BY appointment_date DESC,created_at_utc DESC", connection); using var reader = command.ExecuteReader(); var result = new List<Appointment>();
        while (reader.Read()) result.Add(new Appointment(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? "" : reader.GetString(3), reader.GetString(4), reader.GetDateTime(5), reader.GetString(6), reader.GetDateTime(7)));
        return result;
    }

    public void Add(Appointment appointment)
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("INSERT INTO appointments(id,property_code,property_title,name,email,phone,appointment_date,appointment_time,created_at_utc,status,revision) VALUES (gen_random_uuid(),@code,@title,@name,@email,@phone,@date,@time,@created,'Solicitado',0)", connection); command.Parameters.AddWithValue("code", appointment.PropertyCode); command.Parameters.AddWithValue("title", appointment.PropertyTitle); command.Parameters.AddWithValue("name", appointment.Name); command.Parameters.AddWithValue("email", appointment.Email); command.Parameters.AddWithValue("phone", appointment.Phone); command.Parameters.AddWithValue("date", appointment.Date.Date); command.Parameters.AddWithValue("time", appointment.Time); command.Parameters.AddWithValue("created", appointment.CreatedAt); command.ExecuteNonQuery();
    }
}

public sealed class VisitCaptureStorage(NpgsqlDataSource dataSource)
{
    public void Add(Appointment appointment, Lead lead)
    {
        using var connection = dataSource.OpenConnection(); using var transaction = connection.BeginTransaction();
        using var appointmentCommand = new NpgsqlCommand("INSERT INTO appointments(id,property_code,property_title,name,email,phone,appointment_date,appointment_time,created_at_utc,status,revision) VALUES (gen_random_uuid(),@code,@title,@name,@email,@phone,@date,@time,@created,'Solicitado',0)", connection, transaction); appointmentCommand.Parameters.AddWithValue("code", appointment.PropertyCode); appointmentCommand.Parameters.AddWithValue("title", appointment.PropertyTitle); appointmentCommand.Parameters.AddWithValue("name", appointment.Name); appointmentCommand.Parameters.AddWithValue("email", appointment.Email); appointmentCommand.Parameters.AddWithValue("phone", appointment.Phone); appointmentCommand.Parameters.AddWithValue("date", appointment.Date.Date); appointmentCommand.Parameters.AddWithValue("time", appointment.Time); appointmentCommand.Parameters.AddWithValue("created", appointment.CreatedAt); appointmentCommand.ExecuteNonQuery();
        using var leadCommand = new NpgsqlCommand("INSERT INTO leads(id,name,email,phone,source,property_code,property_title,message,status,notes,created_at_utc,updated_at_utc,revision) VALUES (@id,@name,@email,@phone,@source,@code,@title,@message,@status,@notes,@created,@updated,0) ON CONFLICT (id) DO NOTHING", connection, transaction); leadCommand.Parameters.AddWithValue("id", Guid.Parse(lead.Id)); leadCommand.Parameters.AddWithValue("name", lead.Name); leadCommand.Parameters.AddWithValue("email", lead.Email); leadCommand.Parameters.AddWithValue("phone", lead.Phone); leadCommand.Parameters.AddWithValue("source", lead.Source); leadCommand.Parameters.AddWithValue("code", lead.PropertyCode); leadCommand.Parameters.AddWithValue("title", lead.PropertyTitle); leadCommand.Parameters.AddWithValue("message", lead.Message); leadCommand.Parameters.AddWithValue("status", lead.Status); leadCommand.Parameters.AddWithValue("notes", lead.Notes); leadCommand.Parameters.AddWithValue("created", lead.CreatedAt); leadCommand.Parameters.AddWithValue("updated", lead.UpdatedAt); leadCommand.ExecuteNonQuery(); transaction.Commit();
    }
}

public sealed class AlertStorage(NpgsqlDataSource dataSource)
{
    public void Add(PropertyAlert alert)
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("INSERT INTO property_alerts(id,email,purpose,type,location,max_price,bedrooms,created_at_utc,active) VALUES (@id,@email,@purpose,@type,@location,@max,@bedrooms,@created,TRUE) ON CONFLICT (id) DO NOTHING", connection); command.Parameters.AddWithValue("id", Guid.Parse(alert.Id)); command.Parameters.AddWithValue("email", alert.Email); command.Parameters.AddWithValue("purpose", alert.Purpose); command.Parameters.AddWithValue("type", alert.Type); command.Parameters.AddWithValue("location", alert.Location); command.Parameters.AddWithValue("max", alert.MaxPrice ?? (object)DBNull.Value); command.Parameters.AddWithValue("bedrooms", alert.Bedrooms ?? (object)DBNull.Value); command.Parameters.AddWithValue("created", alert.CreatedAtUtc); command.ExecuteNonQuery();
    }

    public IReadOnlyList<PropertyAlert> GetAll()
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("SELECT id::text,email,purpose,type,location,max_price,bedrooms,created_at_utc,active FROM property_alerts ORDER BY created_at_utc DESC", connection); using var reader = command.ExecuteReader(); var result = new List<PropertyAlert>();
        while (reader.Read()) result.Add(new PropertyAlert { Id = reader.GetString(0), Email = reader.GetString(1), Purpose = reader.GetString(2), Type = reader.GetString(3), Location = reader.GetString(4), MaxPrice = reader.IsDBNull(5) ? null : reader.GetDecimal(5), Bedrooms = reader.IsDBNull(6) ? null : reader.GetInt32(6), CreatedAtUtc = reader.GetDateTime(7), Active = reader.GetBoolean(8) });
        return result;
    }
}

public sealed class PropertyHistoryStorage(NpgsqlDataSource dataSource)
{
    public void Add(PropertyHistory item)
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("INSERT INTO property_history(id,code,action,title,status,user_name,created_at_utc) VALUES (@id,@code,@action,@title,@status,@user,@created) ON CONFLICT (id) DO NOTHING", connection); command.Parameters.AddWithValue("id", Guid.Parse(item.Id)); command.Parameters.AddWithValue("code", item.Code); command.Parameters.AddWithValue("action", item.Action); command.Parameters.AddWithValue("title", item.Title); command.Parameters.AddWithValue("status", item.Status); command.Parameters.AddWithValue("user", item.User); command.Parameters.AddWithValue("created", item.CreatedAtUtc); command.ExecuteNonQuery();
    }

    public IReadOnlyList<PropertyHistory> GetAll() => Query(null);
    public IReadOnlyList<PropertyHistory> Get(string code) => Query(code);

    private IReadOnlyList<PropertyHistory> Query(string? code)
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("SELECT id::text,code,action,title,status,user_name,created_at_utc FROM property_history WHERE (@code IS NULL OR code=@code) ORDER BY created_at_utc DESC", connection); command.Parameters.AddWithValue("code", code ?? (object)DBNull.Value); using var reader = command.ExecuteReader(); var result = new List<PropertyHistory>();
        while (reader.Read()) result.Add(new PropertyHistory { Id = reader.GetString(0), Code = reader.GetString(1), Action = reader.GetString(2), Title = reader.GetString(3), Status = reader.GetString(4), User = reader.GetString(5), CreatedAtUtc = reader.GetDateTime(6) });
        return result;
    }
}

public sealed class DataDeletionRequestStorage(NpgsqlDataSource dataSource)
{
    public void Add(DataDeletionRequest request)
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("INSERT INTO data_deletion_requests(id,username,role,created_at_utc,status,revision) VALUES (@id,@username,@role,@created,@status,0) ON CONFLICT DO NOTHING", connection); command.Parameters.AddWithValue("id", Guid.Parse(request.Id)); command.Parameters.AddWithValue("username", request.Username); command.Parameters.AddWithValue("role", request.Role); command.Parameters.AddWithValue("created", request.CreatedAtUtc); command.Parameters.AddWithValue("status", request.Status); command.ExecuteNonQuery();
    }
}

public sealed class OwnerPropertyRequestStorage(NpgsqlDataSource dataSource)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public IReadOnlyList<OwnerPropertyRequest> GetAll()
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("SELECT form_json FROM owner_property_requests ORDER BY created_at_utc DESC", connection); using var reader = command.ExecuteReader(); var result = new List<OwnerPropertyRequest>();
        while (reader.Read()) result.Add(JsonSerializer.Deserialize<OwnerPropertyRequest>(reader.GetString(0), JsonOptions) ?? new OwnerPropertyRequest());
        return result;
    }

    public void Add(OwnerPropertyRequest request)
    {
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("INSERT INTO owner_property_requests(id,owner_name,owner_phone,owner_email,title,purpose,type,city,district,exact_address,price,area,description,status,review_note,show_review_note_to_owner,created_at_utc,form_json,revision) VALUES (@id,@owner,@phone,@email,@title,@purpose,@type,@city,@district,@address,@price,@area,@description,@status,@note,@show,@created,@form,0) ON CONFLICT (id) DO NOTHING", connection); command.Parameters.AddWithValue("id", Guid.Parse(request.Id)); command.Parameters.AddWithValue("owner", request.OwnerName ?? ""); command.Parameters.AddWithValue("phone", request.OwnerPhone ?? ""); command.Parameters.AddWithValue("email", request.OwnerEmail ?? ""); command.Parameters.AddWithValue("title", request.Title); command.Parameters.AddWithValue("purpose", request.Purpose); command.Parameters.AddWithValue("type", request.Type); command.Parameters.AddWithValue("city", request.City); command.Parameters.AddWithValue("district", request.District); command.Parameters.AddWithValue("address", request.ExactAddress ?? ""); command.Parameters.AddWithValue("price", request.Price); command.Parameters.AddWithValue("area", request.Area); command.Parameters.AddWithValue("description", request.Description); command.Parameters.AddWithValue("status", request.Status); command.Parameters.AddWithValue("note", request.ReviewNote); command.Parameters.AddWithValue("show", request.ShowReviewNoteToOwner); command.Parameters.AddWithValue("created", request.CreatedAt); command.Parameters.AddWithValue("form", JsonSerializer.Serialize(request, JsonOptions)); command.ExecuteNonQuery();
    }

    public bool UpdateStatus(string id, string status, string note, bool showNoteToOwner)
    {
        if (status is not ("Aceita" or "Recusada")) return false;
        using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("UPDATE owner_property_requests SET status=@status,review_note=@note,show_review_note_to_owner=@show,reviewed_at_utc=CURRENT_TIMESTAMP,revision=revision+1 WHERE id=@id", connection); command.Parameters.AddWithValue("id", Guid.Parse(id)); command.Parameters.AddWithValue("status", status); command.Parameters.AddWithValue("note", note.Trim()); command.Parameters.AddWithValue("show", showNoteToOwner); return command.ExecuteNonQuery() == 1;
    }
}
