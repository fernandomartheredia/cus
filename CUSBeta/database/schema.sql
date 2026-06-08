create database if not exists cus_db
  character set utf8mb4
  collate utf8mb4_0900_ai_ci;

create user if not exists 'cus_user'@'localhost' identified by 'cus_password';
create user if not exists 'cus_user'@'%' identified by 'cus_password';
grant all privileges on cus_db.* to 'cus_user'@'localhost';
grant all privileges on cus_db.* to 'cus_user'@'%';

use cus_db;

create table if not exists users (
  id char(36) primary key,
  email varchar(255) not null unique,
  password_hash varchar(512) not null,
  role varchar(32) not null,
  status varchar(32) not null default 'Active',
  last_login_at datetime(6) null,
  created_at datetime(6) not null,
  updated_at datetime(6) not null,
  deleted_at datetime(6) null,
  index ix_users_email (email),
  index ix_users_status (status)
) engine=InnoDB;

create table if not exists doctors (
  id char(36) primary key,
  user_id char(36) not null unique,
  first_name varchar(120) not null,
  last_name varchar(120) not null,
  dni varchar(32) not null,
  license_number varchar(64) not null,
  license_province varchar(64) not null,
  specialty varchar(120) null,
  phone varchar(40) null,
  signature_file_id char(36) null,
  stamp_file_id char(36) null,
  created_at datetime(6) not null,
  updated_at datetime(6) not null,
  constraint fk_doctors_users foreign key (user_id) references users(id),
  index ix_doctors_license (license_number, license_province)
) engine=InnoDB;

create table if not exists patients (
  id char(36) primary key,
  dni varchar(32) null,
  first_name varchar(120) not null,
  last_name varchar(120) not null,
  birth_date date not null,
  sex varchar(20) not null,
  birth_place varchar(160) null,
  address varchar(255) null,
  city varchar(120) null,
  province varchar(120) null,
  phone varchar(40) null,
  email varchar(255) null,
  created_at datetime(6) not null,
  updated_at datetime(6) not null,
  deleted_at datetime(6) null,
  unique key ux_patients_dni (dni),
  index ix_patients_name (last_name, first_name),
  index ix_patients_deleted (deleted_at)
) engine=InnoDB;

create table if not exists patient_guardians (
  id char(36) primary key,
  patient_id char(36) not null,
  first_name varchar(120) not null,
  last_name varchar(120) not null,
  dni varchar(32) null,
  relationship varchar(80) not null,
  phone varchar(40) null,
  email varchar(255) null,
  created_at datetime(6) not null,
  constraint fk_guardians_patients foreign key (patient_id) references patients(id) on delete cascade,
  index ix_guardians_patient (patient_id)
) engine=InnoDB;

create table if not exists cus_templates (
  id char(36) primary key,
  name varchar(160) not null,
  jurisdiction varchar(120) null,
  version varchar(40) not null,
  schema_json json not null,
  is_active tinyint(1) not null default 1,
  created_at datetime(6) not null,
  unique key ux_templates_name_version (name, version)
) engine=InnoDB;

create table if not exists cus_forms (
  id char(36) primary key,
  template_id char(36) not null,
  patient_id char(36) not null,
  doctor_id char(36) not null,
  status varchar(32) not null,
  issue_date date not null,
  valid_until date null,
  clinical_data_json json not null,
  observations text null,
  aptitude_status varchar(40) not null default 'Pending',
  created_by char(36) not null,
  updated_by char(36) not null,
  created_at datetime(6) not null,
  updated_at datetime(6) not null,
  completed_at datetime(6) null,
  cancelled_at datetime(6) null,
  constraint fk_cus_forms_template foreign key (template_id) references cus_templates(id),
  constraint fk_cus_forms_patient foreign key (patient_id) references patients(id),
  constraint fk_cus_forms_doctor foreign key (doctor_id) references doctors(id),
  constraint fk_cus_forms_created_by foreign key (created_by) references users(id),
  constraint fk_cus_forms_updated_by foreign key (updated_by) references users(id),
  index ix_cus_forms_patient (patient_id, created_at),
  index ix_cus_forms_doctor (doctor_id, created_at),
  index ix_cus_forms_status (status)
) engine=InnoDB;

create table if not exists cus_pdf_files (
  id char(36) primary key,
  cus_form_id char(36) not null,
  file_name varchar(255) not null,
  storage_key varchar(500) not null,
  mime_type varchar(80) not null,
  size_bytes bigint not null,
  sha256_hash char(64) not null,
  version int not null,
  generated_at datetime(6) not null,
  generated_by char(36) not null,
  constraint fk_pdf_form foreign key (cus_form_id) references cus_forms(id) on delete cascade,
  constraint fk_pdf_generated_by foreign key (generated_by) references users(id),
  unique key ux_pdf_form_version (cus_form_id, version),
  index ix_pdf_hash (sha256_hash)
) engine=InnoDB;

create table if not exists delivery_events (
  id char(36) primary key,
  cus_form_id char(36) not null,
  channel varchar(32) not null,
  recipient varchar(255) not null,
  status varchar(32) not null,
  provider_message_id varchar(255) null,
  error_message text null,
  sent_at datetime(6) null,
  created_at datetime(6) not null,
  constraint fk_delivery_form foreign key (cus_form_id) references cus_forms(id) on delete cascade,
  index ix_delivery_form (cus_form_id, created_at),
  index ix_delivery_status (status)
) engine=InnoDB;

create table if not exists share_tokens (
  id char(36) primary key,
  cus_form_id char(36) not null,
  token_hash varchar(128) not null unique,
  channel varchar(32) not null,
  expires_at datetime(6) not null,
  created_by char(36) not null,
  created_at datetime(6) not null,
  last_accessed_at datetime(6) null,
  constraint fk_share_form foreign key (cus_form_id) references cus_forms(id) on delete cascade,
  constraint fk_share_created_by foreign key (created_by) references users(id),
  index ix_share_expiry (expires_at)
) engine=InnoDB;

create table if not exists audit_logs (
  id char(36) primary key,
  user_id char(36) null,
  entity_type varchar(80) not null,
  entity_id char(36) not null,
  action varchar(80) not null,
  ip_address varchar(64) null,
  user_agent varchar(500) null,
  metadata_json json null,
  created_at datetime(6) not null,
  index ix_audit_entity (entity_type, entity_id, created_at),
  index ix_audit_user (user_id, created_at),
  constraint fk_audit_user foreign key (user_id) references users(id)
) engine=InnoDB;

create table if not exists refresh_tokens (
  id char(36) primary key,
  user_id char(36) not null,
  token_hash varchar(128) not null unique,
  expires_at datetime(6) not null,
  revoked_at datetime(6) null,
  ip_address varchar(64) null,
  user_agent varchar(500) null,
  created_at datetime(6) not null,
  constraint fk_refresh_users foreign key (user_id) references users(id) on delete cascade,
  index ix_refresh_user (user_id),
  index ix_refresh_expiry (expires_at)
) engine=InnoDB;

insert into cus_templates (id, name, jurisdiction, version, schema_json, is_active, created_at)
values (
  '00000000-0000-0000-0000-000000000001',
  'CUS Argentina Base',
  'Argentina',
  '1.0',
  json_object(
    'required', json_array('weightKg', 'heightCm', 'physicalExam', 'vaccinationComplete'),
    'sections', json_array('datosPaciente', 'antecedentes', 'examenFisico', 'aptitud')
  ),
  1,
  utc_timestamp(6)
)
on duplicate key update is_active = values(is_active);
