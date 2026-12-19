using KUKULCAN.SharedKernel.HostAuth.Configuration;
using KUKULCAN.SharedKernel.HostAuth.Hosting.Http;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IValidateOptions<HostAuthOptions>, HostAuthOptionsValidator>();
builder.Services
    .AddOptions<HostAuthOptions>()
    .Bind(builder.Configuration.GetSection(HostAuthOptions.SectionName))
    .ValidateOnStart();

var app = builder.Build();

app.UseHostAuthProblemDetails();

app.Run();

public partial class Program { }
