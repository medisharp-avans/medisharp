// Models, enums and DTOs are grouped per epic; this keeps them usable everywhere.
global using Server.Models;
global using Server.Models.Appointments;
global using Server.Models.Claims;
global using Server.Models.GeneralPractitionerPortal;
global using Server.Models.Management;
global using Server.Models.PatientPortal;
global using Server.Models.Privacy;
global using Server.Models.SpecialistPortal;
global using Server.Models.Users;
global using Server.Models.Enums;
global using Server.Models.Enums.Appointments;
global using Server.Models.Enums.Claims;
global using Server.Models.Enums.GeneralPractitionerPortal;
global using Server.Models.Enums.Management;
global using Server.Models.Enums.PatientPortal;
global using Server.Models.Enums.Privacy;
global using Server.Models.Enums.SpecialistPortal;
global using Server.Models.DTO.Claims;
global using Server.Models.DTO.Common;
global using Server.Models.DTO.Requests.Appointments;
global using Server.Models.DTO.Requests.Claims;
global using Server.Models.DTO.Requests.GeneralPractitionerPortal;
global using Server.Models.DTO.Requests.Privacy;
global using Server.Models.DTO.Requests.SpecialistPortal;
global using Server.Models.DTO.Requests.Users;
global using Server.Models.DTO.Responses.Appointments;
global using Server.Models.DTO.Responses.Claims;
global using Server.Models.DTO.Responses.GeneralPractitionerPortal;
global using Server.Models.DTO.Responses.PatientPortal;
global using Server.Models.DTO.Responses.Privacy;
global using Server.Models.DTO.Responses.Users;

// Older migrations use AuditLogConfiguration.
global using Server.Data.Configurations.Privacy;

// Repositories and services, grouped the same way.
global using Server.Repositories.Appointments;
global using Server.Repositories.GeneralPractitionerPortal;
global using Server.Repositories.PatientPortal;
global using Server.Repositories;
global using Server.Repositories.Interfaces;
global using Server.Repositories.Interfaces.Appointments;
global using Server.Repositories.Interfaces.GeneralPractitionerPortal;
global using Server.Repositories.Interfaces.PatientPortal;
global using Server.Repositories.Interfaces.Privacy;
global using Server.Repositories.Interfaces.SpecialistPortal;
global using Server.Repositories.Interfaces.Users;
global using Server.Repositories.Privacy;
global using Server.Repositories.SpecialistPortal;
global using Server.Repositories.Users;
global using Server.Services.Appointments;
global using Server.Services.GeneralPractitionerPortal;
global using Server.Services.PatientPortal;

global using Server.Services.Interfaces;
global using Server.Services.Interfaces.Appointments;
global using Server.Services.Interfaces.GeneralPractitionerPortal;
global using Server.Services.Interfaces.PatientPortal;
global using Server.Services.Interfaces.Privacy;
global using Server.Services.Interfaces.SpecialistPortal;
global using Server.Services.Interfaces.Users;
global using Server.Services.Privacy;
global using Server.Services.SpecialistPortal;
global using Server.Services.Users;

// Page models and test data, grouped per epic as well.
global using Server.Tests.PageModels;
global using Server.Tests.PageModels.Appointments;
global using Server.Tests.PageModels.Dossier;
global using Server.Tests.PageModels.Claims;
global using Server.Tests.PageModels.GeneralPractitionerPortal;
global using Server.Tests.PageModels.PatientPortal;
global using Server.Tests.PageModels.Privacy;
global using Server.Tests.PageModels.SpecialistPortal;
global using Server.Tests.PageModels.Users;
global using Server.Tests.TestDb.DataInitializers.Appointments;
global using Server.Tests.TestDb.DataInitializers.Claims;
global using Server.Tests.TestDb.DataInitializers.GeneralPractitionerPortal;
global using Server.Tests.TestDb.DataInitializers.PatientPortal;
global using Server.Tests.TestDb.QueryHelpers;
global using Server.Data;
global using Server.Exceptions;
global using Server.Services.Interfaces.Claims;
global using Server.Tests.Utils;
global using Server.Utils;
