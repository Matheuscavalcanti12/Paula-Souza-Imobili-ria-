using System.Globalization;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using PaulaSouza.Data;

namespace PaulaSouza.Services;

public interface IPropertyDatabaseService
{
    Task<PublicPropertyListResponse> SearchPublicAsync(PropertyQuery query, CancellationToken ct);
    Task<PublicPropertyResponse?> GetPublicAsync(string code, CancellationToken ct);
    Task<AdminPropertyResponse?> GetAdminAsync(string code, CancellationToken ct);
    Task<AdminPropertyResponse> CreateAsync(AdminPropertyRequest request, CancellationToken ct);
    Task<AdminPropertyResponse?> UpdateAsync(string code, AdminPropertyRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(string code, CancellationToken ct);
}

public sealed class PropertyDatabaseService(IConfiguration configuration, NpgsqlDataSource dataSource) : IPropertyDatabaseService
{
    private readonly string connectionString = configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("ConnectionStrings:Default não foi configurada.");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private NpgsqlConnection Open() => dataSource.CreateConnection();

    public async Task<PublicPropertyListResponse> SearchPublicAsync(PropertyQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        await using var connection = Open();
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        var where = new List<string> { "p.status = 'Publicado'" };
        var priceExpression = query.Purpose?.StartsWith("Loc", StringComparison.OrdinalIgnoreCase) == true
            ? "COALESCE(p.rent_price, 0)"
            : "p.price";

        void Add(string name, string sql, object? value)
        {
            if (value is not null && (value is not string s || !string.IsNullOrWhiteSpace(s)))
            {
                where.Add(sql);
                command.Parameters.AddWithValue(name, value);
            }
        }

        Add("purpose", "LOWER(p.purpose) = LOWER(@purpose) OR LOWER(p.additional_purpose) = LOWER(@purpose)", query.Purpose);
        Add("type", "LOWER(p.type) = LOWER(@type)", query.Type);
        Add("city", "LOWER(p.city) = LOWER(@city)", query.City);
        Add("district", "LOWER(p.district) = LOWER(@district)", query.District);
        Add("code", "LOWER(p.code) = LOWER(@code)", query.Code);
        Add("min", $"{priceExpression} >= @min", query.MinPrice);
        Add("max", $"{priceExpression} <= @max", query.MaxPrice);
        if (query.Bedrooms is not null)
        {
            where.Add("p.bedrooms >= @bedrooms");
            command.Parameters.AddWithValue("bedrooms", query.Bedrooms.Value);
        }

        var predicate = "WHERE " + string.Join(" AND ", where.Select(x => x.Contains(" OR ", StringComparison.Ordinal) ? $"({x})" : x));
        command.CommandText = $"SELECT COUNT(*) FROM properties p {predicate}; {PublicSelectSql} {predicate} ORDER BY p.featured DESC, p.updated_at_utc DESC, p.id LIMIT @limit OFFSET @offset";
        command.Parameters.AddWithValue("limit", pageSize);
        command.Parameters.AddWithValue("offset", (page - 1) * pageSize);

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        var total = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
        await reader.NextResultAsync(ct);
        var items = new List<PublicPropertyResponse>();
        while (await reader.ReadAsync(ct)) items.Add(ReadPublic(reader));
        return new PublicPropertyListResponse(items, page, pageSize, total);
    }

    public async Task<PublicPropertyResponse?> GetPublicAsync(string code, CancellationToken ct) { await using var connection = Open(); await connection.OpenAsync(ct); await using var command = connection.CreateCommand(); command.CommandText = PublicSelectSql + " WHERE p.status = 'Publicado' AND p.code = @code LIMIT 1"; command.Parameters.AddWithValue("code", code); await using var reader = await command.ExecuteReaderAsync(ct); return await reader.ReadAsync(ct) ? ReadPublic(reader) : null; }
    public async Task<AdminPropertyResponse?> GetAdminAsync(string code, CancellationToken ct) { await using var connection = Open(); await connection.OpenAsync(ct); await using var command = connection.CreateCommand(); command.CommandText = AdminSelectSql + " WHERE code = @code LIMIT 1"; command.Parameters.AddWithValue("code", code); await using var reader = await command.ExecuteReaderAsync(ct); return await reader.ReadAsync(ct) ? ReadAdmin(reader) : null; }
    public async Task<AdminPropertyResponse> CreateAsync(AdminPropertyRequest request, CancellationToken ct) => await SaveAsync(request.Code, request, false, ct);
    public async Task<AdminPropertyResponse?> UpdateAsync(string code, AdminPropertyRequest request, CancellationToken ct) => await GetAdminAsync(code, ct) is null ? null : await SaveAsync(code, request, true, ct);
    public async Task<bool> DeleteAsync(string code, CancellationToken ct) { await using var connection = Open(); await connection.OpenAsync(ct); await using var command = connection.CreateCommand(); command.CommandText = "DELETE FROM properties WHERE code = @code"; command.Parameters.AddWithValue("code", code); return await command.ExecuteNonQueryAsync(ct) > 0; }

    private async Task<AdminPropertyResponse> SaveAsync(string originalCode, AdminPropertyRequest request, bool update, CancellationToken ct)
    {
        await using var connection = Open(); await connection.OpenAsync(ct); await using var transaction = await connection.BeginTransactionAsync(ct); await using var command = connection.CreateCommand(); command.Transaction = transaction;
        command.CommandText = update ? "UPDATE properties SET code=@code,title=@title,purpose=@purpose,additional_purpose=@additional_purpose,type=@type,city=@city,district=@district,region=@region,condo=@condo,price=@price,rent_price=@rent_price,area=@area,land_area=@land_area,bedrooms=@bedrooms,suites=@suites,bathrooms=@bathrooms,parking=@parking,condo_fee=@condo_fee,property_tax=@property_tax,property_tax_period=@property_tax_period,description=@description,condo_description=@condo_description,video_url=@video_url,status=@status,featured=@featured,source_url=@source_url,source_updated_at=@source_updated_at,owner_name=@owner_name,owner_phone=@owner_phone,owner_email=@owner_email,exact_address=@exact_address,metadata_json=@metadata,updated_at_utc=CURRENT_TIMESTAMP WHERE code=@original" : "INSERT INTO properties (id,code,title,purpose,additional_purpose,type,city,district,region,condo,price,rent_price,area,land_area,bedrooms,suites,bathrooms,parking,condo_fee,property_tax,property_tax_period,description,condo_description,video_url,status,featured,source_url,source_updated_at,owner_name,owner_phone,owner_email,exact_address,metadata_json,created_at_utc,updated_at_utc) VALUES (gen_random_uuid(),@code,@title,@purpose,@additional_purpose,@type,@city,@district,@region,@condo,@price,@rent_price,@area,@land_area,@bedrooms,@suites,@bathrooms,@parking,@condo_fee,@property_tax,@property_tax_period,@description,@condo_description,@video_url,@status,@featured,@source_url,@source_updated_at,@owner_name,@owner_phone,@owner_email,@exact_address,@metadata,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP)";
        AddParameters(command, request); if (update) command.Parameters.AddWithValue("original", originalCode); await command.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct); return (await GetAdminAsync(request.Code, ct))!;
    }

    private static void AddParameters(NpgsqlCommand c, AdminPropertyRequest r)
    {
        c.Parameters.AddWithValue("code", r.Code); c.Parameters.AddWithValue("title", r.Title); c.Parameters.AddWithValue("purpose", r.Purpose); c.Parameters.AddWithValue("additional_purpose", r.RentPrice is null ? "" : "Locação"); c.Parameters.AddWithValue("type", r.Type); c.Parameters.AddWithValue("city", r.City); c.Parameters.AddWithValue("district", r.District); c.Parameters.AddWithValue("region", r.Region); c.Parameters.AddWithValue("condo", r.Condo); c.Parameters.AddWithValue("price", r.Price); c.Parameters.AddWithValue("rent_price", r.RentPrice ?? (object)DBNull.Value); c.Parameters.AddWithValue("area", r.Area); c.Parameters.AddWithValue("land_area", r.LandArea ?? (object)DBNull.Value); c.Parameters.AddWithValue("bedrooms", r.Bedrooms); c.Parameters.AddWithValue("suites", r.Suites); c.Parameters.AddWithValue("bathrooms", r.Bathrooms); c.Parameters.AddWithValue("parking", r.Parking); c.Parameters.AddWithValue("condo_fee", r.CondoFee ?? (object)DBNull.Value); c.Parameters.AddWithValue("property_tax", r.PropertyTax ?? (object)DBNull.Value); c.Parameters.AddWithValue("property_tax_period", r.PropertyTaxPeriod); c.Parameters.AddWithValue("description", r.Description ?? ""); c.Parameters.AddWithValue("condo_description", r.CondoDescription ?? (object)DBNull.Value); c.Parameters.AddWithValue("video_url", r.VideoUrl ?? (object)DBNull.Value); c.Parameters.AddWithValue("status", r.Status); c.Parameters.AddWithValue("featured", r.Featured); c.Parameters.AddWithValue("source_url", r.SourceUrl ?? (object)DBNull.Value); c.Parameters.AddWithValue("source_updated_at", DateTime.TryParse(r.SourceUpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : (object)DBNull.Value); c.Parameters.AddWithValue("owner_name", r.OwnerName ?? (object)DBNull.Value); c.Parameters.AddWithValue("owner_phone", r.OwnerPhone ?? (object)DBNull.Value); c.Parameters.AddWithValue("owner_email", r.OwnerEmail ?? (object)DBNull.Value); c.Parameters.AddWithValue("exact_address", r.ExactAddress ?? (object)DBNull.Value); c.Parameters.Add(new NpgsqlParameter("metadata", NpgsqlDbType.Jsonb) { Value = JsonSerializer.Serialize(new { r.Photos, r.Amenities }, JsonOptions) });
    }

    private const string PublicSelectSql = "SELECT p.code AS code,p.title AS title,p.purpose AS purpose,p.type AS type,p.city AS city,p.district AS district,p.region AS region,p.condo AS condo,p.price AS price,p.rent_price AS rent_price,p.area AS area,p.land_area AS land_area,p.bedrooms AS bedrooms,p.suites AS suites,p.bathrooms AS bathrooms,p.parking AS parking,p.condo_fee AS condo_fee,p.property_tax AS property_tax,p.property_tax_period AS property_tax_period,p.description AS description,p.condo_description AS condo_description,p.video_url AS video_url,p.featured AS featured,p.metadata_json AS metadata_json,COALESCE((SELECT array_agg(pp.storage_key ORDER BY pp.sort_order, pp.id) FROM property_photos pp WHERE pp.property_id=p.id), ARRAY[]::text[]) AS photo_keys FROM properties p";
    private const string AdminSelectSql = "SELECT id AS id,code AS code,title AS title,purpose AS purpose,additional_purpose AS additional_purpose,type AS type,city AS city,district AS district,region AS region,condo AS condo,price AS price,rent_price AS rent_price,area AS area,land_area AS land_area,bedrooms AS bedrooms,suites AS suites,bathrooms AS bathrooms,parking AS parking,condo_fee AS condo_fee,property_tax AS property_tax,property_tax_period AS property_tax_period,description AS description,condo_description AS condo_description,video_url AS video_url,status AS status,featured AS featured,source_url AS source_url,source_updated_at AS source_updated_at,owner_name AS owner_name,owner_phone AS owner_phone,owner_email AS owner_email,exact_address AS exact_address,view_count AS view_count,unique_viewer_count AS unique_viewer_count,metadata_json AS metadata_json FROM properties";

    private static (string[] Photos, string[] Amenities) ReadMetadata(NpgsqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        if (reader.IsDBNull(ordinal)) return ([], []);
        var metadata = JsonSerializer.Deserialize<Dictionary<string, string[]>>(reader.GetString(ordinal), JsonOptions);
        return (metadata?.GetValueOrDefault("photos") ?? [], metadata?.GetValueOrDefault("amenities") ?? []);
    }

    private static string[] ReadStringArray(NpgsqlDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? [] : reader.GetFieldValue<string[]>(ordinal);
    }

    private static PublicPropertyResponse ReadPublic(NpgsqlDataReader r) { var metadata = ReadMetadata(r, "metadata_json"); var photos = ReadStringArray(r, "photo_keys"); return new PublicPropertyResponse(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.IsDBNull(6)?"":r.GetString(6),r.IsDBNull(7)?"":r.GetString(7),r.GetDecimal(8),Convert.ToDouble(r.GetValue(10), CultureInfo.InvariantCulture),r.GetInt32(12),r.GetInt32(13),r.GetInt32(14),r.GetInt32(15),r.IsDBNull(9)?null:r.GetDecimal(9),r.IsDBNull(11)?null:Convert.ToDecimal(r.GetValue(11), CultureInfo.InvariantCulture),r.IsDBNull(16)?null:r.GetDecimal(16),r.IsDBNull(17)?null:r.GetDecimal(17),r.IsDBNull(18)?"MONTHLY":r.GetString(18),r.GetString(19),r.IsDBNull(20)?null:r.GetString(20),r.IsDBNull(21)?null:r.GetString(21),r.GetBoolean(22),photos,metadata.Amenities); }
    private static AdminPropertyResponse ReadAdmin(NpgsqlDataReader r) { var metadata = ReadMetadata(r, "metadata_json"); return new AdminPropertyResponse(r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(5),r.GetString(6),r.GetString(7),r.IsDBNull(8)?"":r.GetString(8),r.IsDBNull(9)?"":r.GetString(9),r.GetDecimal(10),Convert.ToDouble(r.GetValue(12), CultureInfo.InvariantCulture),r.GetInt32(14),r.GetInt32(15),r.GetInt32(16),r.GetInt32(17),r.IsDBNull(11)?null:r.GetDecimal(11),r.IsDBNull(13)?null:Convert.ToDecimal(r.GetValue(13), CultureInfo.InvariantCulture),r.IsDBNull(18)?null:r.GetDecimal(18),r.IsDBNull(19)?null:r.GetDecimal(19),r.IsDBNull(20)?"MONTHLY":r.GetString(20),r.GetString(21),r.IsDBNull(22)?null:r.GetString(22),r.IsDBNull(23)?null:r.GetString(23),r.GetString(24),r.GetBoolean(25),r.IsDBNull(26)?null:r.GetString(26),r.IsDBNull(27)?null:r.GetValue(27).ToString(),r.IsDBNull(28)?null:r.GetString(28),r.IsDBNull(29)?null:r.GetString(29),r.IsDBNull(30)?null:r.GetString(30),r.IsDBNull(31)?null:r.GetString(31),r.GetInt32(32),r.GetInt32(33),metadata.Photos,metadata.Amenities); }
}
