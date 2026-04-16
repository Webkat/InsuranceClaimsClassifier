using InsuranceClaimsClassifier.Infrastructure;
using InsuranceClaimsClassifier.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Insurance Claims Classifier API",
        Version = "v1",
        Description = "AI-powered insurance claim classification using Claude. " +
                      "Classifies claim type, complexity and flags potential fraud."
    });
});

builder.Services.AddHttpClient<IAnthropicClient, AnthropicClient>();
builder.Services.AddSingleton<IEventLogService, RabbitMqEventLogService>();
builder.Services.AddScoped<IClassificationService, ClassificationService>();
builder.Services.AddScoped<IFraudDetectionService, FraudDetectionService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Insurance Claims Classifier v1");
    c.RoutePrefix = string.Empty;
});

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
