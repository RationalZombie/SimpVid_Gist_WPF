using Microsoft.Win32;
using SimpVid.Core;
using System.Windows;
using System.Windows.Controls;

namespace SimpVid_Gist_WPF
{
    public partial class MainWindow : Window
    {
        private readonly TranscriptService transcripts = new();
        private readonly AiService ai = new();
        private readonly SettingsService settings = new();
        private string? videoTitle;

        public MainWindow()
        {
            InitializeComponent();

            // Load previous user configurations
            LoadFromAppData();

        }

        private async void ExtractButton_Click(object sender, RoutedEventArgs e)
        {
            string videoInput = UrlTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(videoInput))
            {
                MessageBox.Show("Please enter a valid YouTube Video URL or ID", "Invalid Video Information", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // UI Feedback while working
            LanguageCodeComboBox.IsEnabled = false;
            ExtractButton.IsEnabled = false;
            ExtractButton.Content = "Fetching transcript tracks...";
            SummarizeButton.IsEnabled = false;
            SummaryTextBox.Clear();
            videoTitle = null;
            try
            {
                string language = (LanguageCodeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "en";
                var progress = new Progress<string>(message => ExtractButton.Content = message);
                var result = await transcripts.ExtractAsync(videoInput, language, progress);
                videoTitle = result.Title;
                if (result.Text is null)
                {
                    var available = string.Join(", ", result.AvailableLanguages);
                    TranscriptTextBox.Text = $"No captions found for '{language}'. " +
                        $"Available languages: {(available.Length == 0 ? "none" : available)}.";
                }
                else
                {
                    TranscriptTextBox.Text = result.Text;
                    SummarizeButton.IsEnabled = !string.IsNullOrWhiteSpace(result.Text);
                }
            }
            catch (Exception ex)
            {
                TranscriptTextBox.Text = $"Error retrieving transcript:\n{ex.Message}";
            }
            finally
            {
                // Always do these things when done
                LanguageCodeComboBox.IsEnabled = true;
                ExtractButton.IsEnabled = true;
                ExtractButton.Content = "Extract Transcript";
                videoTitleTextBlock.Text = videoTitle;
                videoTitleTextBlock.Visibility = Visibility.Visible;
            }
        }

        /// <summary>
        /// Handle Self-service AI summarization
        /// </summary>
        private async void SummarizeButton_Click(object sender, RoutedEventArgs e)
        {
            SummaryTextBox.Text = "";
            // Grab user information
            string apiKey = ApiKeyTextBox.Password.Trim();
            string transcript = TranscriptTextBox.Text.Trim();
            string apiUrl = BaseUrlTextBox.Text.Trim();
            string modelName = ModelTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                SummaryTextBox.AppendText("Sorry, an AI API key is required. Please insert your AI API key.\n");
                return;
            }
            if (string.IsNullOrWhiteSpace(transcript))
            {
                SummaryTextBox.AppendText("Sorry, please fetch a valid video transcript before summarizing.\n");
                return;
            }
            if (string.IsNullOrWhiteSpace(apiUrl))
            {
                SummaryTextBox.AppendText("Sorry, please enter the AI Base URL.\nYou can save them afterwards.\n");
                return;
            }

            if (string.IsNullOrWhiteSpace(modelName))
            {
                SummaryTextBox.AppendText("Sorry, please enter the Model Name.\nYou can save them afterwards.\n");
                return;
            }
            // Lock UI elements during network traffic
            SummarizeButton.IsEnabled = false;
            ExtractButton.IsEnabled = false;
            SummarizeButton.Content = "Waiting for server to respond...";
            try
            {
                SummaryTextBox.Text = "";
                // Await each chunk as it arrives from the server
                await foreach (string chunk in ai.SummarizeAsync(apiKey, transcript, apiUrl, modelName,
                    videoTitle, SystemPromptTextBox.Text))
                {
                    // Use AppendText for better performance instead of +=
                    SummaryTextBox.AppendText(chunk);
                }
            }
            catch (Exception ex)
            {
                SummaryTextBox.Text = $"AI Error:\n{ex.Message}";
            }
            finally
            {
                SummarizeButton.IsEnabled = true;
                ExtractButton.IsEnabled = true;
                SummarizeButton.Content = "Re-summarize Transcript";

            }
        }

        private void Button_Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                settings.Save(new(BaseUrlTextBox.Text, ModelTextBox.Text, SystemPromptTextBox.Text));
                MessageBox.Show($"Successfully saved your base URL, model name and system prompt.\nAt: {settings.FilePath}\nThe next time you open SimpVid Gist, your data will be automatically read.", "", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save:\n{ex.Message}", "", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void LoadFromAppData()
        {
            try
            {
                var data = settings.Load();
                BaseUrlTextBox.Text = data.BaseUrl;
                ModelTextBox.Text = data.Model;
                SystemPromptTextBox.Text = data.SystemPrompt;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load save data:\n{ex.Message}", "", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void WriteInContent()
        {
            var export = new ExportService(videoTitle, DateTime.Now);
            // Initialize file save dialog box.
            SaveFileDialog saveFileDialog = new SaveFileDialog();
            saveFileDialog.Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*";
            saveFileDialog.DefaultExt = "txt";
            saveFileDialog.FileName = export.SuggestedFileName;

            // If user clicked save...
            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    export.Write(saveFileDialog.FileName, TranscriptTextBox.Text.Trim(), SummaryTextBox.Text.Trim());
                    MessageBox.Show($"File Successfully Saved to\n{saveFileDialog.FileName}", "", MessageBoxButton.OK, MessageBoxImage.Information);

                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to export file: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }

        }

        /// <summary>
        /// Save to *.txt file.
        /// </summary>

        private void Button_Save_Click(object sender, RoutedEventArgs e)
        {
            // If two fields are empty, do not export.
            if (!SummarizeButton.IsEnabled)
            {
                MessageBox.Show("Please extract transcript first", "Nothing Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                WriteInContent();
            }

        }

        private void Button_Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

    }
}
