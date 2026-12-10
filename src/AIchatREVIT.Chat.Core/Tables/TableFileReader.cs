using System;
using System.IO;

namespace AIchatREVIT.Chat.Tables
{
    /// <summary>Bảng đọc từ file hoặc chữ dán, kèm bản chữ (Markdown) sẽ chèn vào tin nhắn.</summary>
    public sealed class TableAttachment
    {
        public TableAttachment(string sourceName, TableData table)
        {
            // Tên file vào dòng giới thiệu và tiêu đề xem trước: một dòng, không ký tự vô hình, không quá dài (bước test N8).
            SourceName = TableBuilder.Short(sourceName, PromptLimits.MaxTableCellChars);
            Table = table ?? throw new ArgumentNullException(nameof(table));
            Markdown = TableMarkdown.Write(table, SourceName);
        }

        /// <summary>Tên file (không có thư mục, đã làm sạch và cắt ngắn), hoặc trống với bảng dán từ Excel.</summary>
        public string SourceName { get; }

        public TableData Table { get; }

        /// <summary>Đúng phần chữ sẽ chèn vào ô nhập (khách thấy trước khi gửi).</summary>
        public string Markdown { get; }
    }

    /// <summary>
    /// Đọc file bảng khách chọn (.csv, .txt, .tsv, .xlsx). Chỉ đọc file, không chạy gì, không ghi gì; quá
    /// <see cref="PromptLimits.MaxTableFileBytes"/> thì từ chối trước khi đọc. Định dạng khác (.xls, .xlsm, .ods…) thì báo cách
    /// lưu lại.
    /// </summary>
    public static class TableFileReader
    {
        public static TableAttachment Read(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentNullException(nameof(path));
            }

            string name = Path.GetFileName(path);
            string extension = Path.GetExtension(path).ToLowerInvariant();
            bool isXlsx = extension == ".xlsx";
            if (!isXlsx && extension != ".csv" && extension != ".txt" && extension != ".tsv")
            {
                throw new TableException(ChatTexts.TableUnsupportedFormat(extension));
            }

            byte[] content = ReadLimited(path);
            TableData table = isXlsx ? XlsxTableReader.Read(content) : DelimitedTableReader.Read(content);
            return new TableAttachment(name, table);
        }

        /// <summary>Đọc cả file nhưng không quá giới hạn (file đang được ghi thêm cũng không làm đọc quá).</summary>
        private static byte[] ReadLimited(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length > PromptLimits.MaxTableFileBytes)
                    {
                        throw new TableException(ChatTexts.TableFileTooLarge(PromptLimits.MaxTableFileBytes));
                    }

                    using (var output = new MemoryStream())
                    {
                        var buffer = new byte[PromptLimits.ReadBufferBytes];
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if (output.Length + read > PromptLimits.MaxTableFileBytes)
                            {
                                throw new TableException(ChatTexts.TableFileTooLarge(PromptLimits.MaxTableFileBytes));
                            }

                            output.Write(buffer, 0, read);
                        }

                        return output.ToArray();
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
            {
                throw new TableException(ChatTexts.TableCannotOpen, ex);
            }
        }
    }
}
