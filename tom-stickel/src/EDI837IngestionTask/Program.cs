using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using EDI837IngestionTask.Data;
using EDI837IngestionTask.Services;
using DotNetEnv;
using Amazon.S3;
using Amazon.Runtime;

namespace EDI837IngestionTask;

class Program
{
    static async Task Main(string[] args)
    {
        var projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\"));
        var envPath = Path.Combine(projectRoot, ".env");
        
        if (File.Exists(envPath))
        {
            Env.Load(envPath);
        }
        
        var connectionString = Environment.GetEnvironmentVariable("DATABASE_CONNECTION_STRING");
        var useS3 = bool.TryParse(Environment.GetEnvironmentVariable("USE_S3"), out var s3Flag) && s3Flag;
        
        var host = Host.CreateDefaultBuilder(args)
            .ConfigureServices((context, services) =>
            {
                services.AddDbContext<Edi837Context>(options =>
                    options.UseSqlServer(connectionString));
                
                services.AddScoped<EdiParserService>();
                
                // Phase 2: Register S3 service
                if (useS3)
                {
                    var awsOptions = new Amazon.Extensions.NETCore.Setup.AWSOptions
                    {
                        Credentials = new BasicAWSCredentials(
                            Environment.GetEnvironmentVariable("AWS_ACCESS_KEY_ID"),
                            Environment.GetEnvironmentVariable("AWS_SECRET_ACCESS_KEY")
                        ),
                        Region = Amazon.RegionEndpoint.GetBySystemName(
                            Environment.GetEnvironmentVariable("AWS_REGION") ?? "us-east-1"
                        )
                    };
                    
                    var serviceUrl = Environment.GetEnvironmentVariable("AWS_SERVICE_URL");
                    if (!string.IsNullOrEmpty(serviceUrl))
                    {
                        var config = new AmazonS3Config
                        {
                            ServiceURL = serviceUrl,
                            ForcePathStyle = true
                        };
                        services.AddSingleton<IAmazonS3>(sp => new AmazonS3Client(
                            awsOptions.Credentials,
                            config
                        ));
                    }
                    else
                    {
                        services.AddAWSService<IAmazonS3>(awsOptions);
                    }
                    
                    services.AddScoped<S3Service>();
                }
            })
            .Build();

        Console.WriteLine("EDI 837 Ingestion Task - Tom Stickel");
        Console.WriteLine($"Database: {connectionString?.Split(';')[1]}");
        
        if (useS3)
        {
            Console.WriteLine("Mode: S3 (Phase 2)");
            await ProcessFromS3(host);
        }
        else
        {
            Console.WriteLine("Mode: Local File (Phase 1)");
            ProcessFromLocalFile(host);
        }
    }

    static void ProcessFromLocalFile(IHost host)
    {
        var ediFilePath = Environment.GetEnvironmentVariable("EDI_FILE_PATH") 
                          ?? @"c:\dev\VA_Projects\tom-stickel\samples\ClaimPayment.edi";
        
        Console.WriteLine($"EDI File: {ediFilePath}");
        Console.WriteLine();

        using var scope = host.Services.CreateScope();
        var parser = scope.ServiceProvider.GetRequiredService<EdiParserService>();
        
        try
        {
            parser.ParseAndSaveEdiFile(ediFilePath);
            Console.WriteLine("\nProcessing complete");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\nError: {ex.Message}");
        }
    }

    static async Task ProcessFromS3(IHost host)
    {
        var bucketName = Environment.GetEnvironmentVariable("S3_BUCKET_NAME");
        var fileKey = Environment.GetEnvironmentVariable("S3_FILE_KEY");
        
        Console.WriteLine($"S3 Bucket: {bucketName}");
        Console.WriteLine($"S3 Key: {fileKey}");
        Console.WriteLine();

        using var scope = host.Services.CreateScope();
        var s3Service = scope.ServiceProvider.GetRequiredService<S3Service>();
        var parser = scope.ServiceProvider.GetRequiredService<EdiParserService>();
        
        try
        {
            using var stream = await s3Service.ReadFileFromS3Async(bucketName, fileKey);
            await parser.ParseAndSaveEdiFileAsync(stream);
            Console.WriteLine("\nProcessing complete");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\nError: {ex.Message}");
        }
    }
}
