using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Syncfusion.EJ2.DocumentEditor;
using Syncfusion.EJ2.SpellChecker;
using WDocument = Syncfusion.DocIO.DLS.WordDocument;
using WFormatType = Syncfusion.DocIO.FormatType;

namespace EJ2DocumentEditorServer.Controllers
{
    /// <summary>
    /// Converts documents for the Syncfusion editor, from what each request carries. Nothing is read from or written to
    /// disk, and no address is fetched: the YMS API stores the documents.
    /// </summary>
    [Route("api/[controller]")]
    public class DocumentEditorController : Controller
    {
        private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
        private const long MaxDocumentBytes = 100L * 1024 * 1024;

        // A Word file in, the editor's document (SFDT) out.
        [HttpPost("Import")]
        [RequestSizeLimit(MaxDocumentBytes)]
        public string Import(IFormCollection data)
        {
            if (data.Files.Count == 0)
                return null;
            var file = data.Files[0];
            using var stream = new MemoryStream();
            file.CopyTo(stream);
            stream.Position = 0;

            WordDocument.MetafileImageParsed += OnMetafileImageParsed;
            WordDocument document = WordDocument.Load(stream, GetFormatType(Path.GetExtension(file.FileName) is { Length: > 1 } extension ? extension.ToLowerInvariant() : ".docx"));
            WordDocument.MetafileImageParsed -= OnMetafileImageParsed;

            string json = Newtonsoft.Json.JsonConvert.SerializeObject(document);
            document.Dispose();
            return json;
        }

        // The editor's document (SFDT) as the request body in, a .docx out. Only the YMS API calls this, to store a
        // form document, so it is not offered to browsers: the proxy doesn't route it and CORS doesn't allow it.
        [HttpPost("Convert")]
        [DisableCors]
        [RequestSizeLimit(MaxDocumentBytes)]
        public async Task<IActionResult> Convert()
        {
            using var reader = new StreamReader(Request.Body);
            var sfdt = await reader.ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(sfdt))
                return BadRequest("No document was sent");

            WDocument document;
            try
            {
                document = WordDocument.Save(sfdt);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return BadRequest("The document could not be read");
            }

            var output = new MemoryStream();
            document.Save(output, WFormatType.Docx);
            document.Close();
            output.Position = 0;
            return File(output, Docx);
        }

        // A .docx from the browser in, the file in the format its name asks for out.
        [HttpPost("Export")]
        [RequestSizeLimit(MaxDocumentBytes)]
        public FileStreamResult Export(IFormCollection data)
        {
            if (data.Files.Count == 0)
                return null;
            string fileName = GetValue(data, "filename");
            string name = fileName;
            int index = name.LastIndexOf('.');
            string format = index > -1 && index < name.Length - 1 ? name.Substring(index) : ".doc";
            Stream stream = new MemoryStream();
            string contentType = "";
            WDocument document = GetDocument(data);
            if (format == ".pdf")
            {
                contentType = "application/pdf";
            }
            else
            {
                WFormatType type = GetWFormatType(format);
                switch (type)
                {
                    case WFormatType.Rtf:
                        contentType = "application/rtf";
                        break;
                    case WFormatType.WordML:
                        contentType = "application/xml";
                        break;
                    case WFormatType.Dotx:
                        contentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.template";
                        break;
                    case WFormatType.Doc:
                    case WFormatType.Dot:
                        contentType = "application/msword";
                        break;
                }
                document.Save(stream, type);
            }
            document.Close();
            stream.Position = 0;
            return new FileStreamResult(stream, contentType)
            {
                FileDownloadName = fileName
            };
        }

        [HttpPost("SpellCheck")]
        public string SpellCheck([FromBody] SpellCheckJsonData spellChecker)
        {
            try
            {
                SpellChecker spellCheck = new SpellChecker();
                spellCheck.GetSuggestions(spellChecker.LanguageID, spellChecker.TexttoCheck, spellChecker.CheckSpelling, spellChecker.CheckSuggestion, spellChecker.AddWord);
                return Newtonsoft.Json.JsonConvert.SerializeObject(spellCheck);
            }
            catch
            {
                return "{\"SpellCollection\":[],\"HasSpellingError\":false,\"Suggestions\":null}";
            }
        }

        [HttpPost("SpellCheckByPage")]
        public string SpellCheckByPage([FromBody] SpellCheckJsonData spellChecker)
        {
            try
            {
                SpellChecker spellCheck = new SpellChecker();
                spellCheck.CheckSpelling(spellChecker.LanguageID, spellChecker.TexttoCheck);
                return Newtonsoft.Json.JsonConvert.SerializeObject(spellCheck);
            }
            catch
            {
                return "{\"SpellCollection\":[],\"HasSpellingError\":false,\"Suggestions\":null}";
            }
        }

        [HttpPost("SystemClipboard")]
        public string SystemClipboard([FromBody] CustomParameter param)
        {
            if (string.IsNullOrEmpty(param?.content))
                return "";
            try
            {
                WordDocument.MetafileImageParsed += OnMetafileImageParsed;
                WordDocument document = WordDocument.LoadString(param.content, GetFormatType(param.type.ToLower()));
                WordDocument.MetafileImageParsed -= OnMetafileImageParsed;
                string json = Newtonsoft.Json.JsonConvert.SerializeObject(document);
                document.Dispose();
                return json;
            }
            catch (Exception)
            {
                return "";
            }
        }

        [HttpPost("RestrictEditing")]
        public string[] RestrictEditing([FromBody] CustomRestrictParameter param)
        {
            if (string.IsNullOrEmpty(param?.passwordBase64))
                return null;
            return WordDocument.ComputeHash(param.passwordBase64, param.saltBase64, param.spinCount);
        }

        public class SpellCheckJsonData
        {
            public int LanguageID { get; set; }
            public string TexttoCheck { get; set; }
            public bool CheckSpelling { get; set; }
            public bool CheckSuggestion { get; set; }
            public bool AddWord { get; set; }
        }

        public class CustomParameter
        {
            public string content { get; set; }
            public string type { get; set; }
        }

        public class CustomRestrictParameter
        {
            public string passwordBase64 { get; set; }
            public string saltBase64 { get; set; }
            public int spinCount { get; set; }
        }

        // Syncfusion has no metafile converter: a metafile image shows as its "image not found" picture.
        private static void OnMetafileImageParsed(object sender, MetafileImageParsedEventArgs args)
        {
            args.ImageStream = GetManifestResourceStream("ImageNotFound.jpg");
        }

        private static Stream GetManifestResourceStream(string fileName)
        {
            var assembly = typeof(WDocument).Assembly;
            foreach (var resourceName in assembly.GetManifestResourceNames())
            {
                if (resourceName.EndsWith("." + fileName))
                    return assembly.GetManifestResourceStream(resourceName);
            }
            return assembly.GetManifestResourceStream(fileName);
        }

        internal static FormatType GetFormatType(string format)
        {
            switch (format?.ToLower())
            {
                case ".dotx":
                case ".docx":
                case ".docm":
                case ".dotm":
                    return FormatType.Docx;
                case ".dot":
                case ".doc":
                    return FormatType.Doc;
                case ".rtf":
                    return FormatType.Rtf;
                case ".txt":
                    return FormatType.Txt;
                case ".xml":
                    return FormatType.WordML;
                case ".html":
                    return FormatType.Html;
                default:
                    throw new NotSupportedException("EJ2 DocumentEditor does not support this file format.");
            }
        }

        internal static WFormatType GetWFormatType(string format)
        {
            switch (format?.ToLower())
            {
                case ".dotx":
                    return WFormatType.Dotx;
                case ".docx":
                    return WFormatType.Docx;
                case ".docm":
                    return WFormatType.Docm;
                case ".dotm":
                    return WFormatType.Dotm;
                case ".dot":
                    return WFormatType.Dot;
                case ".doc":
                    return WFormatType.Doc;
                case ".rtf":
                    return WFormatType.Rtf;
                case ".txt":
                    return WFormatType.Txt;
                case ".xml":
                    return WFormatType.WordML;
                case ".odt":
                    return WFormatType.Odt;
                default:
                    throw new NotSupportedException("EJ2 DocumentEditor does not support this file format.");
            }
        }

        private static string GetValue(IFormCollection data, string key) =>
            data.TryGetValue(key, out var values) && values.Count > 0 ? values[0] : "";

        private static WDocument GetDocument(IFormCollection data)
        {
            using var stream = new MemoryStream();
            data.Files[0].CopyTo(stream);
            stream.Position = 0;
            return new WDocument(stream, WFormatType.Docx);
        }
    }
}
