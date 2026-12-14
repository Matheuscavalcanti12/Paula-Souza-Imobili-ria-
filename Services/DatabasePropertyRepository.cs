using System.Globalization;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

/// <summary>Repositório PostgreSQL do catálogo usado pelo site.</summary>
public sealed class DatabasePropertyRepository(IConfiguration configuration, NpgsqlDataSource dataSource) : IPropertyRepository
{
    private readonly string connectionString = configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("ConnectionStrings:Default não foi configurada.");
    private const string Select = "SELECT id,code,title,purpose,additional_purpose,type,city,district,region,condo,price,rent_price,area,land_area,bedrooms,suites,bathrooms,parking,condo_fee,property_tax,property_tax_period,description,condo_description,video_url,status,featured,source_url,source_updated_at,owner_name,owner_phone,owner_email,exact_address,metadata_json,view_count,unique_viewer_count,last_monthly_report_at FROM properties ORDER BY updated_at_utc DESC";

    public IReadOnlyList<Property> GetAll()
    {
        using var connection = dataSource.OpenConnection();
        var properties = new List<Property>();
        using (var command = new NpgsqlCommand(Select, connection)) using (var reader = command.ExecuteReader()) while (reader.Read()) properties.Add(Read(reader));
        var photos = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        using (var command = new NpgsqlCommand("SELECT p.code,pp.storage_key FROM property_photos pp INNER JOIN properties p ON p.id=pp.property_id ORDER BY p.code,pp.sort_order", connection)) using (var reader = command.ExecuteReader()) while (reader.Read()) { var code = reader.GetString(0); if (!photos.TryGetValue(code, out var list)) photos[code] = list = []; list.Add(reader.GetString(1)); }
        return properties.Select(p => photos.TryGetValue(p.Code, out var stored) && stored.Count > 0 ? p with { Photos = stored.ToArray() } : p).ToList().AsReadOnly();
    }

    public async Task<IReadOnlyList<Property>> SearchPublishedAsync(PropertyCatalogQuery query, CancellationToken ct = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        var where = new List<string> { "p.status = 'Publicado'" };
        var priceExpression = "p.price";
        if (string.Equals(query.Purpose, "Locação", StringComparison.OrdinalIgnoreCase))
            priceExpression = "CASE WHEN p.additional_purpose = 'Locação' THEN COALESCE(p.rent_price, 0) ELSE p.price END";

        void Add(string name, string predicate, object value)
        {
            where.Add(predicate);
            command.Parameters.AddWithValue(name, value);
        }

        if (!string.IsNullOrWhiteSpace(query.Purpose)) Add("purpose", "(p.purpose = @purpose OR p.additional_purpose = @purpose)", query.Purpose);
        if (!string.IsNullOrWhiteSpace(query.Type)) Add("type", "p.type = @type", query.Type);
        if (!string.IsNullOrWhiteSpace(query.City)) Add("city", "p.city ILIKE @city", query.City);
        if (!string.IsNullOrWhiteSpace(query.Location)) Add("location", "concat_ws(' ', p.city, p.district, p.region, p.condo) ILIKE @location", $"%{query.Location.Trim()}%");
        if (!string.IsNullOrWhiteSpace(query.Code)) Add("code", "p.code ILIKE @code", $"%{query.Code.Trim()}%");
        if (query.MinPrice is not null) Add("min_price", $"{priceExpression} >= @min_price", query.MinPrice.Value);
        if (query.MaxPrice is not null) Add("max_price", $"{priceExpression} <= @max_price", query.MaxPrice.Value);
        if (query.Bedrooms is not null) Add("bedrooms", "p.bedrooms >= @bedrooms", query.Bedrooms.Value);
        if (query.Codes is { Count: > 0 })
        {
            Add("codes", "p.code = ANY(@codes)", query.Codes.ToArray());
            command.Parameters["codes"].DataTypeName = "text[]";
        }

        var orderBy = query.Sort switch
        {
            "price" => $"({priceExpression} = 0), {priceExpression}, p.code",
            "price-desc" => $"{priceExpression} DESC, p.code",
            _ => "p.featured DESC, p.updated_at_utc DESC, p.code"
        };
        command.CommandText = $"{CatalogSelectSql} WHERE {string.Join(" AND ", where)} ORDER BY {orderBy}";
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<Property>();
        while (await reader.ReadAsync(ct)) result.Add(ReadCatalog(reader));
        return result.AsReadOnly();
    }

    public async Task<Property?> GetPublishedAsync(string code, CancellationToken ct = default)
        => (await SearchPublishedAsync(new PropertyCatalogQuery(Code: code), ct)).FirstOrDefault(p => p.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

    public void Save(Property property, string? originalCode)
    {
        using var connection = dataSource.OpenConnection(); using var transaction = connection.BeginTransaction();
        if (!string.IsNullOrWhiteSpace(originalCode) && !originalCode.Equals(property.Code, StringComparison.OrdinalIgnoreCase)) { using var remove = new NpgsqlCommand("DELETE FROM properties WHERE code=@code", connection, transaction); remove.Parameters.AddWithValue("code", originalCode); remove.ExecuteNonQuery(); }
        const string sql = "INSERT INTO properties (id,code,title,purpose,additional_purpose,type,city,district,region,condo,price,rent_price,area,land_area,bedrooms,suites,bathrooms,parking,condo_fee,property_tax,property_tax_period,description,condo_description,video_url,status,featured,source_url,source_updated_at,owner_name,owner_phone,owner_email,exact_address,metadata_json,view_count,unique_viewer_count,last_monthly_report_at,created_at_utc,updated_at_utc) VALUES (gen_random_uuid(),@code,@title,@purpose,@additional,@type,@city,@district,@region,@condo,@price,@rent,@area,@land,@bedrooms,@suites,@bathrooms,@parking,@condoFee,@tax,@taxPeriod,@description,@condoDescription,@video,@status,@featured,@source,@sourceUpdated,@ownerName,@ownerPhone,@ownerEmail,@address,@metadata,@views,@uniqueViews,@lastReport,CURRENT_TIMESTAMP,CURRENT_TIMESTAMP) ON CONFLICT (code) DO UPDATE SET title=EXCLUDED.title,purpose=EXCLUDED.purpose,additional_purpose=EXCLUDED.additional_purpose,type=EXCLUDED.type,city=EXCLUDED.city,district=EXCLUDED.district,region=EXCLUDED.region,condo=EXCLUDED.condo,price=EXCLUDED.price,rent_price=EXCLUDED.rent_price,area=EXCLUDED.area,land_area=EXCLUDED.land_area,bedrooms=EXCLUDED.bedrooms,suites=EXCLUDED.suites,bathrooms=EXCLUDED.bathrooms,parking=EXCLUDED.parking,condo_fee=EXCLUDED.condo_fee,property_tax=EXCLUDED.property_tax,property_tax_period=EXCLUDED.property_tax_period,description=EXCLUDED.description,condo_description=EXCLUDED.condo_description,video_url=EXCLUDED.video_url,status=EXCLUDED.status,featured=EXCLUDED.featured,source_url=EXCLUDED.source_url,source_updated_at=EXCLUDED.source_updated_at,owner_name=EXCLUDED.owner_name,owner_phone=EXCLUDED.owner_phone,owner_email=EXCLUDED.owner_email,exact_address=EXCLUDED.exact_address,metadata_json=EXCLUDED.metadata_json,view_count=EXCLUDED.view_count,unique_viewer_count=EXCLUDED.unique_viewer_count,last_monthly_report_at=EXCLUDED.last_monthly_report_at,updated_at_utc=CURRENT_TIMESTAMP";
        using var command = new NpgsqlCommand(sql, connection, transaction); AddParameters(command, property); command.ExecuteNonQuery();
        using var idCommand = new NpgsqlCommand("SELECT id FROM properties WHERE code=@code", connection, transaction); idCommand.Parameters.AddWithValue("code", property.Code); var id = (Guid?)idCommand.ExecuteScalar() ?? throw new InvalidOperationException("O imóvel não foi encontrado após a gravação.");
        using var deletePhotos = new NpgsqlCommand("DELETE FROM property_photos WHERE property_id=@id", connection, transaction); deletePhotos.Parameters.AddWithValue("id", id); deletePhotos.ExecuteNonQuery();
        for (var order = 0; order < property.Photos.Length; order++) { using var photo = new NpgsqlCommand("INSERT INTO property_photos (id,property_id,storage_key,sort_order,created_at_utc) VALUES (gen_random_uuid(),@property,@key,@order,CURRENT_TIMESTAMP)", connection, transaction); photo.Parameters.AddWithValue("property", id); photo.Parameters.AddWithValue("key", property.Photos[order]); photo.Parameters.AddWithValue("order", order); photo.ExecuteNonQuery(); }
        transaction.Commit();
    }

    public void RegisterView(string code, bool unique) { using var connection = dataSource.OpenConnection(); using var command = new NpgsqlCommand("UPDATE properties SET view_count=view_count+1,unique_viewer_count=unique_viewer_count+@unique WHERE code=@code", connection); command.Parameters.AddWithValue("unique", unique ? 1 : 0); command.Parameters.AddWithValue("code", code); command.ExecuteNonQuery(); }

    private static void AddParameters(NpgsqlCommand c, Property p)
    {
        c.Parameters.AddWithValue("code", p.Code); c.Parameters.AddWithValue("title", p.Title); c.Parameters.AddWithValue("purpose", p.Purpose); c.Parameters.AddWithValue("additional", p.AdditionalPurpose); c.Parameters.AddWithValue("type", p.Type); c.Parameters.AddWithValue("city", p.City); c.Parameters.AddWithValue("district", p.District); c.Parameters.AddWithValue("region", p.Region); c.Parameters.AddWithValue("condo", p.Condo); c.Parameters.AddWithValue("price", p.Price); c.Parameters.AddWithValue("rent", p.RentPrice ?? (object)DBNull.Value); c.Parameters.AddWithValue("area", p.Area); c.Parameters.AddWithValue("land", p.LandArea ?? (object)DBNull.Value); c.Parameters.AddWithValue("bedrooms", p.Bedrooms); c.Parameters.AddWithValue("suites", p.Suites); c.Parameters.AddWithValue("bathrooms", p.Bathrooms); c.Parameters.AddWithValue("parking", Math.Max(0, p.Parking)); c.Parameters.AddWithValue("condoFee", p.CondoFee ?? (object)DBNull.Value); c.Parameters.AddWithValue("tax", p.PropertyTax ?? (object)DBNull.Value); c.Parameters.AddWithValue("taxPeriod", p.PropertyTaxPeriod); c.Parameters.AddWithValue("description", p.Description ?? ""); c.Parameters.AddWithValue("condoDescription", string.IsNullOrWhiteSpace(p.CondoDescription) ? DBNull.Value : p.CondoDescription); c.Parameters.AddWithValue("video", string.IsNullOrWhiteSpace(p.VideoUrl) ? DBNull.Value : p.VideoUrl); c.Parameters.AddWithValue("status", p.Status); c.Parameters.AddWithValue("featured", p.Featured); c.Parameters.AddWithValue("source", string.IsNullOrWhiteSpace(p.SourceUrl) ? DBNull.Value : p.SourceUrl); c.Parameters.AddWithValue("sourceUpdated", DateTime.TryParse(p.SourceUpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var source) ? source : DBNull.Value); c.Parameters.AddWithValue("ownerName", string.IsNullOrWhiteSpace(p.OwnerName) ? DBNull.Value : p.OwnerName); c.Parameters.AddWithValue("ownerPhone", string.IsNullOrWhiteSpace(p.OwnerPhone) ? DBNull.Value : p.OwnerPhone); c.Parameters.AddWithValue("ownerEmail", string.IsNullOrWhiteSpace(p.OwnerEmail) ? DBNull.Value : p.OwnerEmail); c.Parameters.AddWithValue("address", string.IsNullOrWhiteSpace(p.ExactAddress) ? DBNull.Value : p.ExactAddress); c.Parameters.Add(new NpgsqlParameter("metadata", NpgsqlDbType.Jsonb) { Value = JsonSerializer.Serialize(new { photos = p.Photos, amenities = p.Amenities }) }); c.Parameters.AddWithValue("views", p.ViewCount); c.Parameters.AddWithValue("uniqueViews", p.UniqueViewerCount); c.Parameters.AddWithValue("lastReport", p.LastMonthlyReportAt ?? (object)DBNull.Value);
    }

    private const string CatalogSelectSql = "SELECT p.id,p.code,p.title,p.purpose,p.additional_purpose,p.type,p.city,p.district,p.region,p.condo,p.price,p.rent_price,p.area,p.land_area,p.bedrooms,p.suites,p.bathrooms,p.parking,p.condo_fee,p.property_tax,p.property_tax_period,p.description,p.condo_description,p.video_url,p.status,p.featured,p.source_url,p.source_updated_at,p.owner_name,p.owner_phone,p.owner_email,p.exact_address,p.metadata_json,p.view_count,p.unique_viewer_count,p.last_monthly_report_at,COALESCE((SELECT array_agg(pp.storage_key ORDER BY pp.sort_order) FROM property_photos pp WHERE pp.property_id=p.id), ARRAY[]::text[]) FROM properties p";

    private static Property ReadCatalog(NpgsqlDataReader reader)
    {
        var property = Read(reader);
        var photos = reader.GetFieldValue<string[]>(36);
        return photos.Length == 0 ? property : property with { Photos = photos };
    }

    private static Property Read(NpgsqlDataReader r)
    {
        var metadata = r.IsDBNull(32) ? (JsonElement?)null : JsonDocument.Parse(r.GetString(32)).RootElement; var photos = metadata?.TryGetProperty("photos", out var photoData) == true ? photoData.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToArray() : []; var amenities = metadata?.TryGetProperty("amenities", out var amenityData) == true ? amenityData.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToArray() : [];
        return new Property(r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(5),r.GetString(6),r.GetString(7),r.IsDBNull(8)?"":r.GetString(8),r.IsDBNull(9)?"":r.GetString(9),r.GetDecimal(10),Convert.ToDouble(r.GetValue(12), CultureInfo.InvariantCulture),r.GetInt32(14),r.GetInt32(16),r.GetInt32(17),r.GetString(21),photos,r.GetBoolean(25),r.IsDBNull(26)?"":r.GetString(26)){ Status=r.GetString(24), Suites=r.GetInt32(15), LandArea=r.IsDBNull(13)?null:Convert.ToDouble(r.GetValue(13), CultureInfo.InvariantCulture), CondoFee=r.IsDBNull(18)?null:r.GetDecimal(18), PropertyTax=r.IsDBNull(19)?null:r.GetDecimal(19), PropertyTaxPeriod=r.IsDBNull(20)?"MONTHLY":r.GetString(20), CondoDescription=r.IsDBNull(22)?"":r.GetString(22), VideoUrl=r.IsDBNull(23)?"":r.GetString(23), AdditionalPurpose=r.IsDBNull(4)?"":r.GetString(4), RentPrice=r.IsDBNull(11)?null:r.GetDecimal(11), Amenities=amenities, SourceUpdatedAt=r.IsDBNull(27)?"":r.GetValue(27).ToString()??"", OwnerName=r.IsDBNull(28)?"":r.GetString(28), OwnerPhone=r.IsDBNull(29)?"":r.GetString(29), OwnerEmail=r.IsDBNull(30)?"":r.GetString(30), ExactAddress=r.IsDBNull(31)?"":r.GetString(31), ViewCount=r.GetInt32(33), UniqueViewerCount=r.GetInt32(34), LastMonthlyReportAt=r.IsDBNull(35)?null:r.GetDateTime(35)};
    }
}
