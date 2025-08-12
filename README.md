# PDF Document Verification Library

A VB.NET library for extracting and verifying payment information from PDF documents using PdfPig and Azure Document Intelligence OCR.

**Main File**: `PdfDocumentVerifier.vb` - Contains the complete library implementation

## Features

- **🔍 Smart Text Detection**: Uses PdfPig for fast initial text scanning
- **🤖 Advanced OCR**: Leverages Azure Document Intelligence for high-accuracy text extraction
- **📄 Page Extraction**: Extracts only relevant pages to optimize processing
- **✅ Payment Verification**: Compares extracted payment numbers with user input
- **📊 Confidence Scoring**: Provides similarity percentages for verification results
- **🏗️ Library Architecture**: Clean API for integration into larger projects
- **⚡ Efficient Processing**: Processes only pages containing target text

## Prerequisites

1. **.NET 9.0** or later
2. **Azure Document Intelligence resource**:
   - Create an Azure Document Intelligence resource in the Azure portal
   - Get the endpoint URL and API key

## Installation

### NuGet Packages Required

```xml
<PackageReference Include="UglyToad.PdfPig" Version="0.1.8" />
<PackageReference Include="Azure.AI.DocumentIntelligence" Version="1.0.0-beta.2" />
<PackageReference Include="itext7" Version="8.0.2" />
<PackageReference Include="Microsoft.Extensions.Configuration" Version="8.0.0" />
<PackageReference Include="Microsoft.Extensions.Configuration.Json" Version="8.0.0" />
```

### Setup

1. **Restore NuGet packages**:
   ```bash
   dotnet restore
   ```

2. **Build the application**:
   ```bash
   dotnet build
   ```

## Usage

### Basic Library Usage

```vb
' Create and configure the verifier
Dim verifier As New PdfDocumentVerifier() With {
    .SearchText = "payment of goods/service",
    .AzureEndpoint = "https://your-endpoint.cognitiveservices.azure.com/",
    .AzureApiKey = "your-api-key",
    .KeepExtractedPdf = False
}

' Verify a document
Dim result As DocumentVerificationResult = verifier.VerifyDocument("document.pdf", "123456789")

' Check results
If result.ProcessingSuccessful Then
    If result.IsMatch Then
        Console.WriteLine($"✅ Payment verified with {result.ConfidencePercentage:P1} confidence")
    Else
        Console.WriteLine($"❌ Payment mismatch - {result.ConfidencePercentage:P1} confidence")
    End If
Else
    Console.WriteLine($"Error: {result.ErrorMessage}")
End If
```

### Console Application Example

The included console application demonstrates the library usage:

   ```bash
   dotnet run
   ```

The console app will prompt you for:
1. **PDF file path** - Path to the PDF document to process
2. **Payment number** - Expected payment number for verification
3. **Results** - Displays match status, confidence percentage, and extracted information

## Library API

### `PdfDocumentVerifier` Class

#### Properties
- **`SearchText`** - Text to search for in PDF pages (default: "payment of goods/service")
- **`PaymentNumberSearchPatterns`** - Array of patterns to find payment numbers (default: ["payment number"])
- **`AzureEndpoint`** - Azure Document Intelligence endpoint URL
- **`AzureApiKey`** - Azure Document Intelligence API key
- **`TempDirectory`** - Directory for temporary files (default: system temp)
- **`KeepExtractedPdf`** - Whether to save extracted PDF file (default: False)

#### Methods
- **`VerifyDocument(pdfPath, paymentNumber)`** - Main verification method

### `DocumentVerificationResult` Class

#### Properties
- **`IsMatch`** - Boolean indicating if payment numbers match (100% confidence threshold)
- **`ConfidencePercentage`** - Similarity score between extracted and user payment numbers (0.0-1.0)
- **`ExtractedPaymentNumber`** - Payment number found in the document
- **`UserEnteredPaymentNumber`** - Cleaned user input (numbers only)
- **`FoundPages`** - List of page numbers containing the search text
- **`ProcessingSuccessful`** - Whether the operation completed successfully
- **`ErrorMessage`** - Error details if processing failed
- **`ExtractedPdfPath`** - Path to the extracted PDF file (if kept)

## Integration Examples

### Web API Integration

```vb
<ApiController>
<Route("api/verification")>
Public Class DocumentController
    Private ReadOnly _verifier As PdfDocumentVerifier
    
    Public Sub New()
        _verifier = New PdfDocumentVerifier() With {
            .AzureEndpoint = "https://your-endpoint.cognitiveservices.azure.com/",
            .AzureApiKey = "your-api-key",
            .KeepExtractedPdf = False
        }
    End Sub
    
    <HttpPost("verify")>
    Public Function VerifyDocument(<FromForm> file As IFormFile, <FromForm> paymentNumber As String) As IActionResult
        ' Save uploaded file temporarily
        Dim tempPath = Path.GetTempFileName() & ".pdf"
        Using stream As New FileStream(tempPath, FileMode.Create)
            file.CopyTo(stream)
        End Using
        
        Try
            ' Verify the document
            Dim result = _verifier.VerifyDocument(tempPath, paymentNumber)
            
            Return Ok(New With {
                .success = result.ProcessingSuccessful,
                .isMatch = result.IsMatch,
                .confidence = result.ConfidencePercentage,
                .extractedPaymentNumber = result.ExtractedPaymentNumber
            })
        Finally
            File.Delete(tempPath)
        End Try
    End Function
End Class
```

### Dependency Injection

```vb
' Service registration
services.AddScoped(Of IDocumentVerifier, PdfDocumentVerifier)()

' Usage in service
Public Class PaymentService
    Private ReadOnly _verifier As IDocumentVerifier
    
    Public Sub New(verifier As IDocumentVerifier)
        _verifier = verifier
    End Sub
    
    Public Function ValidatePayment(pdfPath As String, paymentNumber As String) As Boolean
        Dim result = _verifier.VerifyDocument(pdfPath, paymentNumber)
        Return result.IsMatch AndAlso result.ProcessingSuccessful
    End Function
End Class
```

### Batch Processing

```vb
Public Function ProcessBatch(documents As List(Of DocumentInfo)) As List(Of VerificationResult)
    Dim verifier As New PdfDocumentVerifier()
    Dim results As New List(Of VerificationResult)
    
    For Each doc In documents
        Dim result = verifier.VerifyDocument(doc.Path, doc.ExpectedPaymentNumber)
        results.Add(New VerificationResult With {
            .DocumentId = doc.Id,
            .IsValid = result.IsMatch,
            .Confidence = result.ConfidencePercentage
        })
    Next
    
    Return results
End Function
```

## Configuration

### appsettings.json (Optional)

```json
{
  "AzureDocumentIntelligence": {
    "Endpoint": "https://your-endpoint.cognitiveservices.azure.com/",
    "ApiKey": "your-api-key"
  }
}
```

**Note**: The library requires Azure Document Intelligence credentials to be configured either through `appsettings.json` or provided when creating the `PdfDocumentVerifier` instance.

## File Structure

- **`PdfDocumentVerifier.vb`** - Main library file containing the `PdfDocumentVerifier` class and `DocumentVerificationResult` class
- **`documentextraction.vbproj`** - Project file with NuGet package references
- **`appsettings.json`** - Optional configuration file for Azure credentials
- **`README.md`** - This documentation file

### Azure Credentials Configuration

#### Option 1: Using appsettings.json (Recommended)
```json
{
  "AzureDocumentIntelligence": {
    "Endpoint": "https://your-endpoint.cognitiveservices.azure.com/",
    "ApiKey": "your-actual-api-key"
  }
}
```

#### Option 2: Direct Configuration
```vb
Dim verifier As New PdfDocumentVerifier() With {
    .AzureEndpoint = "https://your-endpoint.cognitiveservices.azure.com/",
    .AzureApiKey = "your-actual-api-key"
}
```

#### Option 3: Environment Variables
```vb
Dim verifier As New PdfDocumentVerifier() With {
    .AzureEndpoint = Environment.GetEnvironmentVariable("AZURE_DOCUMENT_INTELLIGENCE_ENDPOINT"),
    .AzureApiKey = Environment.GetEnvironmentVariable("AZURE_DOCUMENT_INTELLIGENCE_API_KEY")
}
```

### Other Customizable Settings

```vb
Dim verifier As New PdfDocumentVerifier() With {
    .SearchText = "invoice number",  ' Change search criteria
    .PaymentNumberSearchPatterns = {"payment ref", "reference"}, ' Add more patterns
    .KeepExtractedPdf = True  ' Save extracted pages for inspection
}
```

## How It Works

1. **📄 Text Scanning**: Uses PdfPig to quickly scan all pages for the specified search text
2. **✂️ Page Extraction**: Extracts only pages containing the target text to a smaller PDF
3. **🤖 OCR Processing**: Sends the extracted PDF to Azure Document Intelligence for detailed text extraction (synchronous)
4. **🔍 Pattern Matching**: Searches the OCR results for payment number patterns
5. **🧮 Number Extraction**: Extracts and cleans payment numbers (removes non-numeric characters)
6. **📊 Comparison**: Compares extracted payment number with user input using similarity algorithms
7. **✅ Verification**: Returns match result with confidence percentage

## Supported PDF Types

- **Text-based PDFs**: Direct text extraction with Azure verification
- **Scanned/Image PDFs**: Full OCR processing via Azure Document Intelligence  
- **Mixed Documents**: Handles both text and image content
- **Large Documents**: Efficiently processes large files by extracting relevant pages only

## Error Handling

The library provides comprehensive error handling for:
- Missing or invalid PDF files (returns error in `ErrorMessage`)
- Azure API authentication issues (empty result returned)
- Network connectivity problems (caught in try/catch blocks)
- Invalid payment number patterns (returns empty string)
- PDF processing failures (returns `ProcessingSuccessful = False`)

## Performance Considerations

- **Cost Optimization**: Only sends relevant pages to Azure (reduces API costs)
- **Speed**: PdfPig pre-filtering significantly reduces processing time
- **Memory**: Processes documents in chunks to handle large files
- **Scalability**: Synchronous design ensures predictable execution and simplified debugging

## Example Output

### With appsettings.json configured:
```
✅ Azure credentials loaded from appsettings.json
Enter PDF file path: input.pdf
Enter payment number to verify: 1234567890
Processing...

=== VERIFICATION RESULTS ===
Processing Successful: True
Is Match: True
Confidence: 100.00%
Extracted Payment Number: 1234567890
User Payment Number: 1234567890
Found on Pages: 3, 7
Extracted PDF saved to: extracted_pages.pdf
```

### Without appsettings.json (manual input):
```
Azure Document Intelligence configuration required:

Enter Azure Document Intelligence Endpoint URL: https://your-endpoint.cognitiveservices.azure.com/
Enter Azure Document Intelligence API Key: your-api-key

✅ Azure credentials configured manually
Enter PDF file path: input.pdf
Enter payment number to verify: 1234567890
Processing...

=== VERIFICATION RESULTS ===
Processing Successful: True
Is Match: True
Confidence: 100.00%
Extracted Payment Number: 1234567890
User Payment Number: 1234567890
Found on Pages: 3, 7
```

## Dependencies

- **UglyToad.PdfPig**: Fast PDF text extraction and page analysis
- **Azure.AI.DocumentIntelligence**: Advanced OCR and document processing  
- **iText7**: PDF manipulation and page extraction
- **Microsoft.Extensions.Configuration**: Configuration management
- **System.Text.Json**: JSON serialization for Azure responses

## License

This project is provided as-is for educational and commercial use.

## Azure Pricing

Azure Document Intelligence is a paid service. The library optimizes costs by:
- Processing only relevant pages (not entire documents)
- Using efficient prebuilt-read model
- Avoiding unnecessary API calls through PdfPig pre-filtering

Check [Azure pricing](https://azure.microsoft.com/pricing/details/cognitive-services/document-intelligence/) for current rates.