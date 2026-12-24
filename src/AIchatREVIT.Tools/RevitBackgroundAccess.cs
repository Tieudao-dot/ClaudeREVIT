using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt vẽ shop, việc A4: phần Revit của việc mở ngầm một BẢN TẠM của file .rvt / .rfa (chỉ chạy trên luồng chính, gọi qua
    /// <see cref="BackgroundRevitReader"/>). Đây là CHỖ DUY NHẤT của add-in gọi <c>OpenDocumentFile</c>; tài liệu mở ra luôn
    /// đóng bằng <c>Close(false)</c>: không lưu, không lưu thành, không đồng bộ, không mở Transaction. Chưa chạy trên Revit thật.
    /// </summary>
    public sealed class RevitBackgroundAccess : IBackgroundRevit
    {
        private readonly Application _application;
        private readonly int _runningYear;

        public RevitBackgroundAccess(Application application)
        {
            _application = application ?? throw new ArgumentNullException(nameof(application));
            _runningYear = int.TryParse(application.VersionNumber, out int year) ? year : 0;
        }

        public bool IsOpenInRevit(string originalPath)
        {
            foreach (Document document in _application.Documents)
            {
                string path = document.PathName;
                if (!string.IsNullOrEmpty(path) && string.Equals(path, originalPath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public RevitFileInfo Inspect(string path)
        {
            try
            {
                using BasicFileInfo info = BasicFileInfo.Extract(path);
                int.TryParse(info.Format, out int year);
                bool newer = info.IsSavedInLaterVersion || (_runningYear > 0 && year > _runningYear);
                return new RevitFileInfo(true, year, newer, info.IsWorkshared, info.IsCentral);
            }
            catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException || ex is ArgumentException || ex is InvalidOperationException
                || ex is IOException)
            {
                return new RevitFileInfo(false, 0, false, false, false);
            }
        }

        public IReadOnlyList<string> UnloadLinks(string tempPath)
        {
            ModelPath path = ModelPathUtils.ConvertUserVisiblePathToModelPath(tempPath);
            using TransmissionData? data = TransmissionData.ReadTransmissionData(path);
            if (data == null)
            {
                return new string[0];
            }

            var names = new List<string>();
            bool failed = false;
            int changed = 0;
            foreach (ElementId id in data.GetAllExternalFileReferenceIds())
            {
                // Từng liên kết một: một cái không đặt được không kéo theo các cái còn lại bị nạp.
                try
                {
                    using ExternalFileReference reference = data.GetLastSavedReferenceData(id);
                    if (reference == null)
                    {
                        continue;
                    }

                    names.Add(System.IO.Path.GetFileName(ModelPathUtils.ConvertModelPathToUserVisiblePath(reference.GetPath())));
                    data.SetDesiredReferenceData(id, reference.GetPath(), reference.PathType, false);
                    changed++;
                }
                catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException || ex is ArgumentException || ex is InvalidOperationException)
                {
                    failed = true;
                }
            }

            if (changed > 0)
            {
                data.IsTransmitted = true;
                TransmissionData.WriteTransmissionData(path, data);
            }

            return failed ? throw new RevitLinksPartlyLoadedException(names) : names;
        }

        public IBackgroundRevitDocument Open(string tempPath, bool workshared)
        {
            using var options = new OpenOptions { Audit = false, AllowOpeningLocalByWrongUser = true };
            if (workshared)
            {
                options.DetachFromCentralOption = DetachFromCentralOption.DetachAndPreserveWorksets;
                using var worksets = new WorksetConfiguration(WorksetConfigurationOption.CloseAllWorksets);
                options.SetOpenWorksetsConfiguration(worksets);
            }

            Document document;
            try
            {
                document = _application.OpenDocumentFile(ModelPathUtils.ConvertUserVisiblePathToModelPath(tempPath), options);
            }
            catch (Autodesk.Revit.Exceptions.CorruptModelException ex)
            {
                throw new RevitFileDamagedException(ex.Message);
            }

            return new BackgroundDocument(document);
        }

        private sealed class BackgroundDocument : IBackgroundRevitDocument
        {
            private readonly Document _document;

            public BackgroundDocument(Document document)
            {
                _document = document;
            }

            public RevitModelFacts Extract() => RevitModelExtractor.Extract(_document);

            public bool CloseWithoutSaving() => _document.Close(false);
        }
    }
}
