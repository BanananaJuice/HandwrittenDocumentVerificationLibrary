' =============================================================================
' PDF Document Text Extraction and Verification Library
' =============================================================================
' A library for extracting specific pages from PDF documents based on text content
' and verifying payment numbers using Azure Document Intelligence OCR
' =============================================================================

Imports System
Imports System.IO
Imports System.Linq
Imports System.Threading.Tasks
Imports System.Text.Json
Imports UglyToad.PdfPig
Imports UglyToad.PdfPig.Content
Imports Microsoft.Extensions.Configuration
Imports iText.Kernel.Pdf
Imports Azure
Imports Azure.AI.DocumentIntelligence

' =============================================================================
' VERIFICATION RESULT DATA STRUCTURE
' =============================================================================
Public Class DocumentVerificationResult
    Public Property IsMatch As Boolean
    Public Property ConfidencePercentage As Double
    Public Property ExtractedPaymentNumber As String
    Public Property UserEnteredPaymentNumber As String
    Public Property FoundPages As List(Of Integer)
    Public Property ErrorMessage As String
    Public Property ProcessingSuccessful As Boolean
    Public Property ExtractedPdfPath As String

    Public Sub New()
        FoundPages = New List(Of Integer)
        ProcessingSuccessful = False
        IsMatch = False
        ConfidencePercentage = 0.0
        ExtractedPaymentNumber = ""
        UserEnteredPaymentNumber = ""
        ErrorMessage = ""
        ExtractedPdfPath = ""
    End Sub
End Class

' =============================================================================
' PDF DOCUMENT VERIFICATION LIBRARY CLASS
' =============================================================================
Public Class PdfDocumentVerifier
    
    ' =============================================================================
    ' CONFIGURATION PROPERTIES
    ' =============================================================================
    Public Property SearchText As String = "payment of goods/service"
    Public Property PaymentNumberSearchPatterns As String() = {"payment number"}
    Public Property AzureEndpoint As String = ""
    Public Property AzureApiKey As String = ""
    Public Property TempDirectory As String = Path.GetTempPath()
    Public Property KeepExtractedPdf As Boolean = False
    
    ' =============================================================================
    ' MAIN PUBLIC API - VERIFY DOCUMENT WITH PAYMENT NUMBER
    ' =============================================================================
    Public Function VerifyDocument(pdfFilePath As String, userPaymentNumber As String) As DocumentVerificationResult
        Dim result As New DocumentVerificationResult()
        
        Try
            ' Validate inputs
            If Not File.Exists(pdfFilePath) Then
                result.ErrorMessage = $"PDF file not found: {pdfFilePath}"
                Return result
            End If
            
            If String.IsNullOrWhiteSpace(userPaymentNumber) Then
                result.ErrorMessage = "User payment number cannot be empty"
                Return result
            End If
            
            If String.IsNullOrWhiteSpace(AzureEndpoint) OrElse String.IsNullOrWhiteSpace(AzureApiKey) Then
                result.ErrorMessage = "Azure Document Intelligence configuration required"
                Return result
            End If
            
            ' Step 1: Find pages containing target text
            result.FoundPages = ScanPdfForTargetText(pdfFilePath, SearchText)
            
            If result.FoundPages.Count = 0 Then
                result.ErrorMessage = $"No pages found containing text: '{SearchText}'"
                Return result
            End If
            
            ' Step 2: Extract found pages to PDF
            Dim extractedPdfPath As String
            If KeepExtractedPdf Then
                extractedPdfPath = Path.Combine(Directory.GetCurrentDirectory(), "extracted_pages.pdf")
            Else
                extractedPdfPath = Path.Combine(TempDirectory, $"extracted_pages_{Guid.NewGuid()}.pdf")
            End If
            
            If Not ExtractSpecificPagesToNewPdf(pdfFilePath, result.FoundPages, extractedPdfPath) Then
                result.ErrorMessage = "Failed to extract pages from PDF"
                Return result
            End If
            
            result.ExtractedPdfPath = extractedPdfPath
            
            Try
                ' Step 3: Process with Azure Document Intelligence
                result.ExtractedPaymentNumber = ProcessPdfWithAzureOcr(extractedPdfPath)
                
                If String.IsNullOrEmpty(result.ExtractedPaymentNumber) Then
                    result.ErrorMessage = "Payment number not found in extracted pages"
                    Return result
                End If
                
                ' Step 4: Compare and calculate confidence
                result.UserEnteredPaymentNumber = CleanPaymentNumber(userPaymentNumber)
                result.ConfidencePercentage = CalculateSimilarityScore(result.ExtractedPaymentNumber, result.UserEnteredPaymentNumber)
                result.IsMatch = result.ConfidencePercentage = 1 ' 80% threshold for match
                result.ProcessingSuccessful = True
                
            Finally
                ' Clean up temporary file only if not keeping it
                If Not KeepExtractedPdf Then
                    Try
                        If File.Exists(extractedPdfPath) Then File.Delete(extractedPdfPath)
                    Catch
                        ' Ignore cleanup errors
                    End Try
                End If
            End Try
            
        Catch ex As Exception
            result.ErrorMessage = $"Processing error: {ex.Message}"
        End Try
        
        Return result
    End Function
    
    ' =============================================================================
    ' SCAN PDF FOR TARGET TEXT USING PDFPIG
    ' =============================================================================
    Private Function ScanPdfForTargetText(pdfPath As String, searchText As String) As List(Of Integer)
        Dim foundPages As New List(Of Integer)
        
        Using document As UglyToad.PdfPig.PdfDocument = UglyToad.PdfPig.PdfDocument.Open(pdfPath)
            For pageNumber As Integer = 1 To document.NumberOfPages
                Try
                    Dim page As Page = document.GetPage(pageNumber)
                    Dim pageText As String = page.Text
                    Dim words = page.GetWords()
                    Dim wordText As String = String.Join(" ", words.Select(Function(w) w.Text))
                    Dim combinedText As String = pageText & " " & wordText
                    
                    If Not String.IsNullOrWhiteSpace(combinedText) AndAlso
                       combinedText.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0 Then
                        foundPages.Add(pageNumber)
                    End If
                    
                Catch
                    ' Skip pages that can't be processed
                    Continue For
                End Try
            Next
        End Using
        
        Return foundPages
    End Function
    
    ' =============================================================================
    ' EXTRACT SPECIFIC PAGES TO NEW PDF USING ITEXT7
    ' =============================================================================
    Private Function ExtractSpecificPagesToNewPdf(sourcePdfPath As String, pageNumbers As List(Of Integer), outputPdfPath As String) As Boolean
        Try
            If File.Exists(outputPdfPath) Then File.Delete(outputPdfPath)
            
            Using sourceReader As New iText.Kernel.Pdf.PdfReader(sourcePdfPath)
                Using sourceDocument As New iText.Kernel.Pdf.PdfDocument(sourceReader)
                    Using destinationWriter As New iText.Kernel.Pdf.PdfWriter(outputPdfPath)
                        Using destinationDocument As New iText.Kernel.Pdf.PdfDocument(destinationWriter)
                            
                            Dim sortedPages = pageNumbers.OrderBy(Function(p) p).ToList()
                            For Each pageNum As Integer In sortedPages
                                sourceDocument.CopyPagesTo(pageNum, pageNum, destinationDocument)
                            Next
                            
                        End Using
                    End Using
                End Using
            End Using
            
            Return True
            
        Catch
            Return False
        End Try
    End Function
    
    ' =============================================================================
    ' PROCESS PDF WITH AZURE DOCUMENT INTELLIGENCE OCR
    ' =============================================================================
    Private Function ProcessPdfWithAzureOcr(pdfPath As String) As String
        Try
            Dim client As New DocumentIntelligenceClient(New Uri(AzureEndpoint), New AzureKeyCredential(AzureApiKey))
            Dim pdfBytes As Byte() = File.ReadAllBytes(pdfPath)
            Dim pdfData As BinaryData = BinaryData.FromBytes(pdfBytes)
            
            Dim operation As Operation(Of AnalyzeResult) = client.AnalyzeDocument(
                WaitUntil.Completed,
                "prebuilt-read",
                pdfData)
            
            Dim analysisResult As AnalyzeResult = operation.Value
            Return ExtractAndCleanPaymentNumber(analysisResult)
            
        Catch
            Return ""
        End Try
    End Function
    
    ' =============================================================================
    ' EXTRACT AND CLEAN PAYMENT NUMBER FROM AZURE OCR RESULTS
    ' =============================================================================
    Private Function ExtractAndCleanPaymentNumber(analysisResult As AnalyzeResult) As String
        Try
            Dim allText As String = ""
            
            If analysisResult.Paragraphs IsNot Nothing Then
                For Each paragraph In analysisResult.Paragraphs
                    allText += paragraph.Content + " "
                Next
            End If
            
            If analysisResult.Content IsNot Nothing Then
                allText += analysisResult.Content
            End If
            
            For Each pattern In PaymentNumberSearchPatterns
                Dim patternIndex As Integer = allText.IndexOf(pattern, StringComparison.OrdinalIgnoreCase)
                
                If patternIndex >= 0 Then
                    Dim afterPattern As String = allText.Substring(patternIndex + pattern.Length)
                    Dim paymentNumber As String = ExtractNumberAfterPattern(afterPattern)
                    
                    If Not String.IsNullOrEmpty(paymentNumber) Then
                        Return paymentNumber
                    End If
                End If
            Next
            
            Return ""
            
        Catch
            Return ""
        End Try
    End Function
    
    ' =============================================================================
    ' EXTRACT NUMBER AFTER PATTERN AND CLEAN IT
    ' =============================================================================
    Private Function ExtractNumberAfterPattern(textAfterPattern As String) As String
        Try
            Dim searchText As String = textAfterPattern.Substring(0, Math.Min(50, textAfterPattern.Length))
            Dim digitMatches = System.Text.RegularExpressions.Regex.Matches(searchText, "\d+")
            
            If digitMatches.Count > 0 Then
                Dim combinedNumber As String = ""
                For Each digitMatch As System.Text.RegularExpressions.Match In digitMatches
                    If digitMatch.Index < 50 Then
                        combinedNumber += digitMatch.Value
                        If combinedNumber.Length >= 20 Then Exit For
                    End If
                Next
                
                If combinedNumber.Length >= 3 AndAlso combinedNumber.Length <= 20 Then
                    Return combinedNumber
                End If
            End If
            
            Dim match As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(textAfterPattern, "\d{3,20}")
            If match.Success Then
                Return match.Value
            End If
            
            Return ""
            
        Catch
            Return ""
        End Try
    End Function
    
    ' =============================================================================
    ' CLEAN PAYMENT NUMBER (REMOVE NON-NUMERIC CHARACTERS)
    ' =============================================================================
    Private Function CleanPaymentNumber(paymentNumber As String) As String
        Return System.Text.RegularExpressions.Regex.Replace(paymentNumber, "[^0-9]", "")
    End Function
    
    ' =============================================================================
    ' CALCULATE SIMILARITY SCORE BETWEEN TWO STRINGS
    ' =============================================================================
    Private Function CalculateSimilarityScore(str1 As String, str2 As String) As Double
        If String.IsNullOrEmpty(str1) AndAlso String.IsNullOrEmpty(str2) Then Return 1.0
        If String.IsNullOrEmpty(str1) OrElse String.IsNullOrEmpty(str2) Then Return 0.0
        If str1.Equals(str2, StringComparison.OrdinalIgnoreCase) Then Return 1.0
        
        Dim distance As Integer = CalculateLevenshteinDistance(str1, str2)
        Dim maxLength As Integer = Math.Max(str1.Length, str2.Length)
        Dim similarity As Double = 1.0 - (distance / maxLength)
        
        Return Math.Max(0.0, similarity)
    End Function
    
    ' =============================================================================
    ' CALCULATE LEVENSHTEIN DISTANCE BETWEEN TWO STRINGS
    ' =============================================================================
    Private Function CalculateLevenshteinDistance(str1 As String, str2 As String) As Integer
        Dim len1 As Integer = str1.Length
        Dim len2 As Integer = str2.Length
        Dim matrix(len1, len2) As Integer
        
        For i As Integer = 0 To len1
            matrix(i, 0) = i
        Next
        For j As Integer = 0 To len2
            matrix(0, j) = j
        Next
        
        For i As Integer = 1 To len1
            For j As Integer = 1 To len2
                Dim cost As Integer = If(str1(i - 1) = str2(j - 1), 0, 1)
                matrix(i, j) = Math.Min(Math.Min(
                    matrix(i - 1, j) + 1,
                    matrix(i, j - 1) + 1),
                    matrix(i - 1, j - 1) + cost)
            Next
        Next
        
        Return matrix(len1, len2)
    End Function
    
End Class

' =============================================================================
' EXAMPLE CONSOLE APPLICATION (FOR TESTING)
' =============================================================================
Module Program
    Sub Main(args As String())
        Try
            MainSync()
        Catch ex As Exception
            Console.WriteLine($"Error: {ex.Message}")
        End Try
        
        Console.WriteLine("Press any key to exit...")
        Console.ReadKey()
    End Sub
    
    Private Sub MainSync()
        ' Example usage of the library
        Dim verifier As New PdfDocumentVerifier()
        
        ' Configure Azure credentials
        ConfigureAzureCredentials(verifier)
        
        ' Get user input
        Console.Write("Enter PDF file path: ")
        Dim pdfPath As String = Console.ReadLine()
        
        Console.Write("Enter payment number to verify: ")
        Dim paymentNumber As String = Console.ReadLine()
        
        ' Verify the document
        Console.WriteLine("Processing...")
        Dim result As DocumentVerificationResult = verifier.VerifyDocument(pdfPath, paymentNumber)
        
        ' Display results
        Console.WriteLine()
        Console.WriteLine("=== VERIFICATION RESULTS ===")
        Console.WriteLine($"Processing Successful: {result.ProcessingSuccessful}")
        Console.WriteLine($"Is Match: {result.IsMatch}")
        Console.WriteLine($"Confidence: {result.ConfidencePercentage:P2}")
        Console.WriteLine($"Extracted Payment Number: {result.ExtractedPaymentNumber}")
        Console.WriteLine($"User Payment Number: {result.UserEnteredPaymentNumber}")
        Console.WriteLine($"Found on Pages: {String.Join(", ", result.FoundPages)}")
        
        If Not String.IsNullOrEmpty(result.ExtractedPdfPath) Then
            Console.WriteLine($"Extracted PDF saved to: {result.ExtractedPdfPath}")
        End If
        
        If Not String.IsNullOrEmpty(result.ErrorMessage) Then
            Console.WriteLine($"Error: {result.ErrorMessage}")
        End If
    End Sub
    
    ' =============================================================================
    ' CONFIGURE AZURE CREDENTIALS FROM CONFIG FILE OR USER INPUT
    ' =============================================================================
    Private Sub ConfigureAzureCredentials(verifier As PdfDocumentVerifier)
        ' Try to load from config file first
        Try
            Dim config As IConfiguration = New ConfigurationBuilder() _
                .SetBasePath(Directory.GetCurrentDirectory()) _
                .AddJsonFile("appsettings.json", optional:=True) _
                .Build()
            
            Dim endpoint As String = config("AzureDocumentIntelligence:Endpoint")
            Dim apiKey As String = config("AzureDocumentIntelligence:ApiKey")
            
            If Not String.IsNullOrWhiteSpace(endpoint) AndAlso Not String.IsNullOrWhiteSpace(apiKey) AndAlso
               Not endpoint.Contains("your-document-intelligence") AndAlso Not apiKey.Contains("your-api-key") Then
                ' Valid configuration found
                verifier.AzureEndpoint = endpoint
                verifier.AzureApiKey = apiKey
                Console.WriteLine("✅ Azure credentials loaded from appsettings.json")
                Return
            End If
        Catch
            ' Config file not found or invalid, continue to manual input
        End Try
        
        ' Prompt user for credentials if not found in config
        Console.WriteLine("Azure Document Intelligence configuration required:")
        Console.WriteLine()
        
        Console.Write("Enter Azure Document Intelligence Endpoint URL: ")
        verifier.AzureEndpoint = Console.ReadLine()
        
        Console.Write("Enter Azure Document Intelligence API Key: ")
        verifier.AzureApiKey = Console.ReadLine()
        
        Console.WriteLine()
        
        ' Validate the entered credentials
        If String.IsNullOrWhiteSpace(verifier.AzureEndpoint) OrElse String.IsNullOrWhiteSpace(verifier.AzureApiKey) Then
            Console.WriteLine("❌ Error: Both endpoint and API key are required!")
            Environment.Exit(1)
        End If
        
        Console.WriteLine("✅ Azure credentials configured manually")
    End Sub
End Module