using Amazon.S3;
using Amazon.S3.Model;

namespace EDI837IngestionTask.Services;

public class S3Service
{
    private readonly IAmazonS3 _s3Client;

    public S3Service(IAmazonS3 s3Client)
    {
        _s3Client = s3Client;
    }

    /// <summary>
    /// Reads an EDI file from S3 bucket asynchronously
    /// </summary>
    public async Task<Stream> ReadFileFromS3Async(string bucketName, string key)
    {
        Console.WriteLine($"Reading file from S3: s3://{bucketName}/{key}");
        
        try
        {
            var request = new GetObjectRequest
            {
                BucketName = bucketName,
                Key = key
            };

            var response = await _s3Client.GetObjectAsync(request);
            
            Console.WriteLine($"Successfully retrieved file from S3 (Size: {response.ContentLength} bytes)");
            
            // Return the response stream - caller is responsible for disposal
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex)
        {
            Console.WriteLine($"S3 Error: {ex.Message}");
            throw new Exception($"Failed to read file from S3: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Lists all EDI files in an S3 bucket
    /// </summary>
    public async Task<List<string>> ListEdiFilesAsync(string bucketName, string prefix = "")
    {
        Console.WriteLine($"Listing EDI files in S3 bucket: {bucketName}");
        
        var ediFiles = new List<string>();
        
        try
        {
            var request = new ListObjectsV2Request
            {
                BucketName = bucketName,
                Prefix = prefix
            };

            ListObjectsV2Response response;
            do
            {
                response = await _s3Client.ListObjectsV2Async(request);
                
                foreach (var obj in response.S3Objects)
                {
                    // Filter for .edi or .EDI files
                    if (obj.Key.EndsWith(".edi", StringComparison.OrdinalIgnoreCase))
                    {
                        ediFiles.Add(obj.Key);
                    }
                }

                request.ContinuationToken = response.NextContinuationToken;
            } while (response.IsTruncated);

            Console.WriteLine($"Found {ediFiles.Count} EDI files in bucket");
            
            return ediFiles;
        }
        catch (AmazonS3Exception ex)
        {
            Console.WriteLine($"S3 Error listing files: {ex.Message}");
            throw new Exception($"Failed to list files in S3: {ex.Message}", ex);
        }
    }
}
