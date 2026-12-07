-- Paula Souza - esquema inicial MySQL 8.4 / utf8mb4
-- Execute com uma conta de migração, não com o usuário de runtime.
SET NAMES utf8mb4;
SET time_zone = '+00:00';

CREATE TABLE IF NOT EXISTS users (
    id CHAR(36) NOT NULL PRIMARY KEY,
    user_name VARCHAR(256) NOT NULL,
    normalized_user_name VARCHAR(256) NOT NULL,
    email VARCHAR(256) NOT NULL,
    normalized_email VARCHAR(256) NOT NULL,
    email_confirmed TINYINT(1) NOT NULL DEFAULT 0,
    password_hash LONGTEXT NULL,
    security_stamp VARCHAR(64) NULL,
    concurrency_stamp VARCHAR(64) NULL,
    phone_number VARCHAR(32) NULL,
    phone_number_confirmed TINYINT(1) NOT NULL DEFAULT 0,
    two_factor_enabled TINYINT(1) NOT NULL DEFAULT 0,
    lockout_end_utc DATETIME(6) NULL,
    lockout_enabled TINYINT(1) NOT NULL DEFAULT 1,
    access_failed_count INT NOT NULL DEFAULT 0,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_at_utc DATETIME(6) NOT NULL,
    last_login_at_utc DATETIME(6) NULL,
    UNIQUE KEY ux_users_normalized_user_name (normalized_user_name),
    UNIQUE KEY ux_users_normalized_email (normalized_email),
    KEY ix_users_active (is_active),
    KEY ix_users_lockout_end (lockout_end_utc)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS roles (
    id CHAR(36) NOT NULL PRIMARY KEY,
    name VARCHAR(256) NOT NULL,
    normalized_name VARCHAR(256) NOT NULL,
    concurrency_stamp VARCHAR(64) NULL,
    UNIQUE KEY ux_roles_normalized_name (normalized_name)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS user_consents (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    user_id CHAR(36) NOT NULL,
    terms_version VARCHAR(32) NOT NULL,
    privacy_version VARCHAR(32) NOT NULL,
    accepted_at_utc DATETIME(6) NOT NULL,
    KEY ix_user_consents_user_date (user_id, accepted_at_utc),
    CONSTRAINT fk_user_consents_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS user_roles (
    user_id CHAR(36) NOT NULL,
    role_id CHAR(36) NOT NULL,
    PRIMARY KEY (user_id, role_id),
    CONSTRAINT fk_user_roles_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
    CONSTRAINT fk_user_roles_role FOREIGN KEY (role_id) REFERENCES roles(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS user_claims (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    user_id CHAR(36) NOT NULL,
    claim_type VARCHAR(256) NULL,
    claim_value LONGTEXT NULL,
    KEY ix_user_claims_user (user_id),
    CONSTRAINT fk_user_claims_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS user_logins (
    login_provider VARCHAR(128) NOT NULL,
    provider_key VARCHAR(128) NOT NULL,
    provider_display_name LONGTEXT NULL,
    user_id CHAR(36) NOT NULL,
    PRIMARY KEY (login_provider, provider_key),
    KEY ix_user_logins_user (user_id),
    CONSTRAINT fk_user_logins_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS user_tokens (
    user_id CHAR(36) NOT NULL,
    login_provider VARCHAR(128) NOT NULL,
    name VARCHAR(128) NOT NULL,
    value LONGTEXT NULL,
    PRIMARY KEY (user_id, login_provider, name),
    CONSTRAINT fk_user_tokens_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS owner_profiles (
    id CHAR(36) NOT NULL PRIMARY KEY,
    user_id CHAR(36) NOT NULL,
    full_name VARCHAR(120) NOT NULL,
    phone VARCHAR(30) NOT NULL,
    document_number VARCHAR(32) NULL,
    created_at_utc DATETIME(6) NOT NULL,
    UNIQUE KEY ux_owner_profiles_user (user_id),
    CONSTRAINT fk_owner_profiles_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS properties (
    id CHAR(36) NOT NULL PRIMARY KEY,
    code VARCHAR(40) NOT NULL,
    title VARCHAR(120) NOT NULL,
    purpose VARCHAR(20) NOT NULL,
    additional_purpose VARCHAR(20) NULL,
    type VARCHAR(60) NOT NULL,
    city VARCHAR(80) NOT NULL,
    district VARCHAR(100) NOT NULL,
    region VARCHAR(100) NULL,
    condo VARCHAR(120) NULL,
    price DECIMAL(15,2) NOT NULL DEFAULT 0,
    rent_price DECIMAL(15,2) NULL,
    area DECIMAL(15,2) NOT NULL DEFAULT 0,
    land_area DECIMAL(15,2) NULL,
    bedrooms INT NOT NULL DEFAULT 0,
    suites INT NOT NULL DEFAULT 0,
    bathrooms INT NOT NULL DEFAULT 0,
    parking INT NOT NULL DEFAULT 0,
    condo_fee DECIMAL(15,2) NULL,
    property_tax DECIMAL(15,2) NULL,
    property_tax_period VARCHAR(20) NULL,
    description TEXT NOT NULL,
    condo_description TEXT NULL,
    video_url VARCHAR(500) NULL,
    status VARCHAR(20) NOT NULL,
    featured TINYINT(1) NOT NULL DEFAULT 0,
    source_url VARCHAR(500) NULL,
    source_updated_at DATETIME(6) NULL,
    owner_name VARCHAR(120) NULL,
    owner_phone VARCHAR(30) NULL,
    owner_email VARCHAR(180) NULL,
    exact_address VARCHAR(240) NULL,
    view_count INT NOT NULL DEFAULT 0,
    unique_viewer_count INT NOT NULL DEFAULT 0,
    last_monthly_report_at DATETIME(6) NULL,
    created_at_utc DATETIME(6) NOT NULL,
    updated_at_utc DATETIME(6) NOT NULL,
    UNIQUE KEY ux_properties_code (code),
    KEY ix_properties_search (status, purpose, city, district, price),
    KEY ix_properties_featured (status, featured),
    KEY ix_properties_owner_email (owner_email)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS property_photos (
    id CHAR(36) NOT NULL PRIMARY KEY,
    property_id CHAR(36) NOT NULL,
    storage_key VARCHAR(500) NOT NULL,
    sort_order INT NOT NULL DEFAULT 0,
    created_at_utc DATETIME(6) NOT NULL,
    UNIQUE KEY ux_property_photos_key (storage_key),
    KEY ix_property_photos_property (property_id, sort_order),
    CONSTRAINT fk_property_photos_property FOREIGN KEY (property_id) REFERENCES properties(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS favorites (
    user_id CHAR(36) NOT NULL,
    property_id CHAR(36) NOT NULL,
    created_at_utc DATETIME(6) NOT NULL,
    PRIMARY KEY (user_id, property_id),
    CONSTRAINT fk_favorites_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
    CONSTRAINT fk_favorites_property FOREIGN KEY (property_id) REFERENCES properties(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS owner_property_requests (
    id CHAR(36) NOT NULL PRIMARY KEY,
    owner_user_id CHAR(36) NULL,
    owner_name VARCHAR(120) NOT NULL,
    owner_phone VARCHAR(30) NOT NULL,
    owner_email VARCHAR(180) NOT NULL,
    title VARCHAR(120) NOT NULL,
    purpose VARCHAR(20) NOT NULL,
    type VARCHAR(60) NOT NULL,
    city VARCHAR(80) NOT NULL,
    district VARCHAR(100) NOT NULL,
    exact_address VARCHAR(240) NOT NULL,
    price DECIMAL(15,2) NOT NULL DEFAULT 0,
    area DECIMAL(15,2) NOT NULL DEFAULT 0,
    description TEXT NOT NULL,
    status VARCHAR(20) NOT NULL DEFAULT 'Pendente',
    review_note TEXT NULL,
    show_review_note_to_owner TINYINT(1) NOT NULL DEFAULT 0,
    created_at_utc DATETIME(6) NOT NULL,
    reviewed_at_utc DATETIME(6) NULL,
    KEY ix_owner_requests_status_created (status, created_at_utc),
    KEY ix_owner_requests_email (owner_email),
    CONSTRAINT fk_owner_requests_user FOREIGN KEY (owner_user_id) REFERENCES users(id) ON DELETE SET NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS leads (
    id CHAR(36) NOT NULL PRIMARY KEY,
    name VARCHAR(120) NOT NULL,
    email VARCHAR(180) NULL,
    phone VARCHAR(30) NOT NULL,
    source VARCHAR(80) NOT NULL,
    property_id CHAR(36) NULL,
    property_title VARCHAR(120) NULL,
    message TEXT NULL,
    status VARCHAR(30) NOT NULL DEFAULT 'Novo',
    notes TEXT NULL,
    created_at_utc DATETIME(6) NOT NULL,
    updated_at_utc DATETIME(6) NOT NULL,
    KEY ix_leads_status_created (status, created_at_utc),
    CONSTRAINT fk_leads_property FOREIGN KEY (property_id) REFERENCES properties(id) ON DELETE SET NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS appointments (
    id CHAR(36) NOT NULL PRIMARY KEY,
    property_id CHAR(36) NULL,
    property_code VARCHAR(40) NOT NULL,
    property_title VARCHAR(120) NOT NULL,
    name VARCHAR(120) NOT NULL,
    email VARCHAR(180) NULL,
    phone VARCHAR(30) NOT NULL,
    appointment_date DATE NOT NULL,
    appointment_time VARCHAR(20) NOT NULL,
    created_at_utc DATETIME(6) NOT NULL,
    status VARCHAR(30) NOT NULL DEFAULT 'Solicitado',
    KEY ix_appointments_date (appointment_date, status),
    CONSTRAINT fk_appointments_property FOREIGN KEY (property_id) REFERENCES properties(id) ON DELETE SET NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS audit_logs (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    user_id CHAR(36) NULL,
    action VARCHAR(80) NOT NULL,
    entity_type VARCHAR(80) NOT NULL,
    entity_id VARCHAR(80) NULL,
    ip_address VARCHAR(45) NULL,
    details JSON NULL,
    created_at_utc DATETIME(6) NOT NULL,
    KEY ix_audit_entity (entity_type, entity_id, created_at_utc),
    KEY ix_audit_user (user_id, created_at_utc),
    CONSTRAINT fk_audit_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE SET NULL
) ENGINE=InnoDB;

INSERT INTO roles (id, name, normalized_name, concurrency_stamp)
VALUES
    (UUID(), 'Admin', 'ADMIN', UUID()),
    (UUID(), 'Customer', 'CUSTOMER', UUID()),
    (UUID(), 'Owner', 'OWNER', UUID())
ON DUPLICATE KEY UPDATE name = VALUES(name);
