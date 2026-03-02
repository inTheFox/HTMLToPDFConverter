using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using Prism.Commands;
using Prism.Mvvm;
using PuppeteerSharp;
using PuppeteerSharp.Media;

namespace HTMLToPDFConverter.ViewModels
{
    public class ConverterViewModel : BindableBase
    {
        private bool _isFileMode = true;
        private bool _isUrlMode;
        private bool _isRawHtmlMode;
        private string _htmlFilePath = string.Empty;
        private string _url = string.Empty;
        private string _rawHtml = string.Empty;
        private string _outputPdfPath = string.Empty;
        private bool _isConverting;
        private string _statusMessage = "Select an HTML source and click Convert";
        private string _convertButtonText = "Convert to PDF";

        public bool IsFileMode
        {
            get => _isFileMode;
            set => SetProperty(ref _isFileMode, value);
        }

        public bool IsUrlMode
        {
            get => _isUrlMode;
            set => SetProperty(ref _isUrlMode, value);
        }

        public bool IsRawHtmlMode
        {
            get => _isRawHtmlMode;
            set => SetProperty(ref _isRawHtmlMode, value);
        }

        public string HtmlFilePath
        {
            get => _htmlFilePath;
            set => SetProperty(ref _htmlFilePath, value);
        }

        public string Url
        {
            get => _url;
            set => SetProperty(ref _url, value);
        }

        public string RawHtml
        {
            get => _rawHtml;
            set => SetProperty(ref _rawHtml, value);
        }

        public string OutputPdfPath
        {
            get => _outputPdfPath;
            set => SetProperty(ref _outputPdfPath, value);
        }

        public bool IsConverting
        {
            get => _isConverting;
            set
            {
                SetProperty(ref _isConverting, value);
                ConvertCommand.RaiseCanExecuteChanged();
            }
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public string ConvertButtonText
        {
            get => _convertButtonText;
            set => SetProperty(ref _convertButtonText, value);
        }

        public DelegateCommand BrowseHtmlFileCommand { get; }
        public DelegateCommand BrowseOutputCommand { get; }
        public DelegateCommand ConvertCommand { get; }

        public ConverterViewModel()
        {
            BrowseHtmlFileCommand = new DelegateCommand(BrowseHtmlFile);
            BrowseOutputCommand = new DelegateCommand(BrowseOutput);
            ConvertCommand = new DelegateCommand(async () => await ConvertAsync(), CanConvert);

            PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(HtmlFilePath) or nameof(Url) or nameof(RawHtml)
                    or nameof(OutputPdfPath) or nameof(IsFileMode) or nameof(IsUrlMode) or nameof(IsRawHtmlMode))
                {
                    ConvertCommand.RaiseCanExecuteChanged();
                }
            };
        }

        private void BrowseHtmlFile()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "HTML Files (*.html;*.htm)|*.html;*.htm|All Files (*.*)|*.*",
                Title = "Select HTML File"
            };

            if (dialog.ShowDialog() == true)
            {
                HtmlFilePath = dialog.FileName;

                if (string.IsNullOrEmpty(OutputPdfPath))
                {
                    OutputPdfPath = Path.ChangeExtension(dialog.FileName, ".pdf");
                }
            }
        }

        private void BrowseOutput()
        {
            var dialog = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                Title = "Save PDF As",
                DefaultExt = ".pdf"
            };

            if (!string.IsNullOrEmpty(OutputPdfPath))
            {
                dialog.InitialDirectory = Path.GetDirectoryName(OutputPdfPath) ?? string.Empty;
                dialog.FileName = Path.GetFileName(OutputPdfPath);
            }

            if (dialog.ShowDialog() == true)
            {
                OutputPdfPath = dialog.FileName;
            }
        }

        private bool CanConvert()
        {
            if (IsConverting) return false;
            if (string.IsNullOrWhiteSpace(OutputPdfPath)) return false;

            if (IsFileMode) return !string.IsNullOrWhiteSpace(HtmlFilePath) && File.Exists(HtmlFilePath);
            if (IsUrlMode) return !string.IsNullOrWhiteSpace(Url);
            if (IsRawHtmlMode) return !string.IsNullOrWhiteSpace(RawHtml);

            return false;
        }

        private async Task ConvertAsync()
        {
            IsConverting = true;
            ConvertButtonText = "Converting...";
            StatusMessage = "Downloading browser if needed...";

            try
            {
                var browserFetcher = new BrowserFetcher();
                await browserFetcher.DownloadAsync();

                StatusMessage = "Launching browser...";
                await using var browser = await Puppeteer.LaunchAsync(new LaunchOptions
                {
                    Headless = true
                });

                await using var page = await browser.NewPageAsync();

                // A4 width at 96 DPI = 794px, set viewport to match print width
                await page.SetViewportAsync(new ViewPortOptions
                {
                    Width = 794,
                    Height = 1123
                });

                StatusMessage = "Loading HTML content...";

                if (IsFileMode)
                {
                    var fileUri = new Uri(HtmlFilePath).AbsoluteUri;
                    await page.GoToAsync(fileUri, WaitUntilNavigation.Networkidle0);
                }
                else if (IsUrlMode)
                {
                    await page.GoToAsync(Url, WaitUntilNavigation.Networkidle0);
                }
                else if (IsRawHtmlMode)
                {
                    await page.SetContentAsync(RawHtml, new NavigationOptions
                    {
                        WaitUntil = [WaitUntilNavigation.Networkidle0]
                    });
                }

                StatusMessage = "Fitting content to single page...";

                // Inject CSS to force all content onto one page via shrink-to-fit
                await page.AddStyleTagAsync(new AddTagOptions
                {
                    Content = @"
                        @page { size: A4; margin: 15mm; }
                        html, body {
                            width: 100%;
                            overflow: hidden;
                        }
                    "
                });

                // Measure content height and calculate scale to fit one A4 page
                var bodyHeight = await page.EvaluateExpressionAsync<double>(
                    "document.body.scrollHeight");
                var bodyWidth = await page.EvaluateExpressionAsync<double>(
                    "document.body.scrollWidth");

                // A4 printable area in px at 96 DPI (minus 15mm margins on each side)
                const double a4PrintableWidth = 794.0 - (2 * 56.7);   // ~680px
                const double a4PrintableHeight = 1123.0 - (2 * 56.7); // ~1010px

                var scaleX = bodyWidth > a4PrintableWidth ? a4PrintableWidth / bodyWidth : 1.0;
                var scaleY = bodyHeight > a4PrintableHeight ? a4PrintableHeight / bodyHeight : 1.0;
                var scale = Math.Min(scaleX, scaleY);
                scale = Math.Clamp(scale, 0.1, 2.0);

                StatusMessage = "Generating PDF...";

                await page.PdfAsync(OutputPdfPath, new PdfOptions
                {
                    Format = PaperFormat.A4,
                    PrintBackground = true,
                    PreferCSSPageSize = false,
                    Scale = (decimal)scale,
                    MarginOptions = new MarginOptions
                    {
                        Top = "15mm",
                        Bottom = "15mm",
                        Left = "15mm",
                        Right = "15mm"
                    }
                });

                StatusMessage = "Conversion completed successfully!";

                var result = MessageBox.Show(
                    "PDF saved successfully!\nDo you want to open the file?",
                    "Success",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (result == MessageBoxResult.Yes)
                {
                    Process.Start(new ProcessStartInfo(OutputPdfPath) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
                MessageBox.Show($"Conversion failed:\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsConverting = false;
                ConvertButtonText = "Convert to PDF";
            }
        }
    }
}
