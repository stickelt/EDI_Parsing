# Phase 2: S3 Integration with Moto Testing

This document explains how to set up and test S3 file ingestion using **moto** for local testing without requiring a real AWS account.

## What is Moto?

**Moto** is a Python library that mocks AWS services locally. It allows you to:
- Test S3 integration without AWS credentials
- Run integration tests in CI/CD pipelines
- Develop offline without internet access
- Avoid AWS charges during development

## Prerequisites

- **Python 3.8+** installed
- **pip** package manager
- **.NET 8 SDK** (already installed)

## Installation

### 1. Install Moto

```powershell
pip install moto[server]
pip install boto3
```

### 2. Verify Installation

```powershell
python -m moto.server --help
```

## Running Moto S3 Server

### Start Moto Server

Open a terminal and run:

```powershell
moto_server s3 -p 5000
```

**Output:**
```
 * Running on http://127.0.0.1:5000/ (Press CTRL+C to quit)
```

The moto S3 server is now running on `http://localhost:5000`.

## Configure Your Application for Moto

### Update `.env` file

Add these S3 configuration variables:

```ini
# Existing variables
DATABASE_CONNECTION_STRING=Server=localhost\SQLEXPRESS;Database=EDI837_TomStickel;Trusted_Connection=True;TrustServerCertificate=True;
EDI_FILE_PATH=c:\dev\VA_Projects\tom-stickel\samples\ClaimPayment.edi
EDIFABRIC_SERIAL_KEY=YOUR_TRIAL_KEY_HERE

# Phase 2: S3 Configuration
USE_S3=false
S3_BUCKET_NAME=edi-files-test
S3_FILE_KEY=ClaimPayment.edi
AWS_ACCESS_KEY_ID=testing
AWS_SECRET_ACCESS_KEY=testing
AWS_SERVICE_URL=http://localhost:5000
AWS_REGION=us-east-1
```

### Key Variables Explained

| Variable | Description |
|----------|-------------|
| `USE_S3` | Set to `true` to read from S3, `false` for local files |
| `S3_BUCKET_NAME` | Name of your S3 bucket (moto will create it) |
| `S3_FILE_KEY` | Object key (path) in the bucket |
| `AWS_ACCESS_KEY_ID` | Fake credentials for moto (can be any value) |
| `AWS_SECRET_ACCESS_KEY` | Fake credentials for moto (can be any value) |
| `AWS_SERVICE_URL` | Moto server endpoint |
| `AWS_REGION` | AWS region (us-east-1 is default) |

## Testing with Moto

### 1. Upload Test File to Moto S3

Create a Python script `upload_test_file.py`:

```python
import boto3
from botocore.client import Config

# Configure S3 client to use Moto
s3_client = boto3.client(
    's3',
    endpoint_url='http://localhost:5000',
    aws_access_key_id='testing',
    aws_secret_access_key='testing',
    region_name='us-east-1',
    config=Config(signature_version='s3v4')
)

# Create bucket
bucket_name = 'edi-files-test'
s3_client.create_bucket(Bucket=bucket_name)
print(f"Created bucket: {bucket_name}")

# Upload EDI file
file_path = r'C:\dev\VA_Projects\tom-stickel\samples\ClaimPayment.edi'
file_key = 'ClaimPayment.edi'

with open(file_path, 'rb') as file_data:
    s3_client.put_object(
        Bucket=bucket_name,
        Key=file_key,
        Body=file_data
    )

print(f"Uploaded: {file_key} to bucket: {bucket_name}")

# List objects to verify
response = s3_client.list_objects_v2(Bucket=bucket_name)
print(f"\nFiles in bucket:")
for obj in response.get('Contents', []):
    print(f"  - {obj['Key']} ({obj['Size']} bytes)")
```

### 2. Run the Upload Script

```powershell
python upload_test_file.py
```

**Expected Output:**
```
Created bucket: edi-files-test
Uploaded: ClaimPayment.edi to bucket: edi-files-test

Files in bucket:
  - ClaimPayment.edi (2847 bytes)
```

### 3. Update Your .NET App to Use S3

Update `.env`:
```ini
USE_S3=true
```

### 4. Run Your Application

```powershell
cd c:\dev\VA_Projects\tom-stickel\src\EDI837IngestionTask
dotnet run
```

The application will now read the EDI file from Moto S3 instead of the local file system!

## How S3 Integration Works

### Architecture

```
┌─────────────────┐
│  Moto S3 Server │ ← Python mock server
│  localhost:5000 │
└────────┬────────┘
         │ HTTP
         ↓
┌─────────────────┐
│   .NET App      │
│  S3Service.cs   │ ← AWS SDK for .NET
└────────┬────────┘
         │
         ↓
┌─────────────────┐
│  EdiParserService│
│  Processes EDI  │
└────────┬────────┘
         │
         ↓
┌─────────────────┐
│  SQL Server     │
│  Database       │
└─────────────────┘
```

### Code Flow

1. **Application starts** → Checks `USE_S3` environment variable
2. **If USE_S3=true** → Creates S3 client pointing to moto
3. **S3Service** → Downloads file from S3 bucket
4. **EdiParserService** → Parses the stream asynchronously
5. **Database** → Saves extracted data

## Production vs Development

### Development (Moto)
```ini
AWS_SERVICE_URL=http://localhost:5000
AWS_ACCESS_KEY_ID=testing
AWS_SECRET_ACCESS_KEY=testing
```

### Production (Real AWS)
```ini
# Remove AWS_SERVICE_URL to use real AWS endpoints
# AWS_SERVICE_URL=  # commented out
AWS_ACCESS_KEY_ID=<your-real-access-key>
AWS_SECRET_ACCESS_KEY=<your-real-secret-key>
AWS_REGION=us-east-1
S3_BUCKET_NAME=production-edi-files
```

## Asynchronous Processing

The S3 integration uses async/await for better performance:

```csharp
// Old synchronous approach
public void ParseAndSaveEdiFile(string filePath)
{
    using var stream = File.OpenRead(filePath);
    // Process synchronously
}

// New asynchronous approach
public async Task ParseAndSaveEdiFileAsync(Stream stream)
{
    // Process asynchronously - doesn't block
    await Task.Run(() => ParseStream(stream));
}
```

**Benefits:**
- Non-blocking I/O operations
- Better scalability for multiple files
- Efficient use of system resources
- Supports concurrent processing

## Testing Checklist

- [ ] Moto server running on localhost:5000
- [ ] Python upload script creates bucket and uploads file
- [ ] `.env` configured with S3 variables
- [ ] `USE_S3=true` in `.env`
- [ ] Application reads from S3 successfully
- [ ] Data saved to SQL Server correctly

## Troubleshooting

### Moto Server Not Found
```
'moto_server' is not recognized...
```
**Solution:** Make sure moto is installed: `pip install moto[server]`

### Connection Refused
```
Unable to connect to localhost:5000
```
**Solution:** Start moto server: `moto_server s3 -p 5000`

### Access Denied
```
Access Denied error from S3
```
**Solution:** With moto, any credentials work. Use `testing` for both access key and secret.

### File Not Found in S3
```
The specified key does not exist
```
**Solution:** Run the Python upload script to populate the bucket.

## Next Steps: Real AWS Integration

When ready for production:

1. Create real S3 bucket in AWS Console
2. Set up IAM user with S3 read permissions
3. Generate access keys
4. Update `.env` with real credentials
5. Remove `AWS_SERVICE_URL` (uses real AWS endpoints)
6. Upload EDI files to S3 bucket
7. Run application

## Additional Resources

- [Moto Documentation](https://docs.getmoto.org/)
- [AWS SDK for .NET S3](https://docs.aws.amazon.com/sdk-for-net/v3/developer-guide/s3-apis-intro.html)
- [EdiFabric Documentation](https://support.edifabric.com/)
