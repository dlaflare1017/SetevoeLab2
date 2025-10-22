using Avalonia.Controls;
using Avalonia.Interactivity;
using Microsoft.Win32.SafeHandles;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FileCopyApp
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private async void BrowseSourceButton_OnClick(object? sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                AllowMultiple = false
            };

            var result = await dialog.ShowAsync(this);
            if (result != null && result.Length > 0)
            {
                SourcePath.Text = result[0];
            }
        }

        private async void BrowseDestinationButton_OnClick(object? sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog();

            var result = await dialog.ShowAsync(this);
            if (!string.IsNullOrWhiteSpace(result))
            {
                DestinationPath.Text = result;
            }
        }

        private async void StartButton_OnClick(object? sender, RoutedEventArgs e)
        {
            string sourcePath = SourcePath.Text;
            string destinationPath = DestinationPath.Text;

            if (!int.TryParse(ThreadsInput.Text, out int threads) || threads <= 0) threads = 1;

            if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(destinationPath))
            {
                await ShowMessage("Ошибка", "Укажите файлы и путь.");
                return;
            }

            // Проверяем, если путь назначения - папка, добавляем имя файла
            if (Directory.Exists(destinationPath))
            {
                destinationPath = Path.Combine(destinationPath, Path.GetFileName(sourcePath));
            }

            ProgressBar.Value = 0;

            try
            {
                await CopyFileAsync(sourcePath, destinationPath, threads);
                await ShowMessage("Успех", "Копирование завершено.");
            }
            catch (System.Exception ex)
            {
                await ShowMessage("Ошибка", ex.Message);
            }
        }

        private async Task CopyFileAsync(string sourcePath, string destinationPath, int threads)
        {
            using SafeFileHandle sourceHandle = File.OpenHandle(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using SafeFileHandle destinationHandle = File.OpenHandle(destinationPath, FileMode.Create, FileAccess.Write, FileShare.Write);
            long fileSize = new FileInfo(sourcePath).Length;

            Task[] tasks = new Task[threads];
            for (int thread = 0; thread < threads; thread++)
            {
                long beginOffset = (fileSize / threads) * thread;
                long endOffset = (thread == threads - 1) ? fileSize : beginOffset + (fileSize / threads);
                Task task = CopyFilePartAsync(sourceHandle, destinationHandle, beginOffset, endOffset, 100.0 / threads);
                tasks[thread] = task;
            }

            ProgressBar.Value = 0.0;
            await Task.WhenAll(tasks);

            RandomAccess.FlushToDisk(destinationHandle);
        }

        private async Task CopyFilePartAsync(SafeFileHandle sourceHandle, SafeFileHandle destinationHandle,
        long beginOffset, long endOffset, double partProgress) 
        {
            Memory<byte> buffer = new Memory<byte>(new byte[1024 * 1024]);
            long fileOffset = beginOffset;
            while (fileOffset < endOffset)
            {
                int bytesRead = await RandomAccess.ReadAsync(sourceHandle, buffer, fileOffset);
                await RandomAccess.WriteAsync(destinationHandle, buffer.Slice(0, bytesRead), fileOffset);
                fileOffset += bytesRead;
            }
            ProgressBar.Value += partProgress;
        }

        private async Task ShowMessage(string title, string message)
        {
            var dialog = new Window
            {
                Title = title,
                Content = new TextBlock { Text = message, Margin = new Avalonia.Thickness(20) },
                Width = 300,
                Height = 150
            };

            await dialog.ShowDialog(this);
        }
    }
}
