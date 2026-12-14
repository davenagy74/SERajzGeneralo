using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace SERajzGeneralo
{
    internal static class AssemblyOccurrenceReader
    {
        private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

        internal static AssemblyReport Read(SolidEdgeFramework.Application application, string mainAssemblyPath,
            List<string> occurrenceDetails = null)
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                throw new InvalidOperationException("Az ASM bejárásához STA szál szükséges.");

            string path = AssemblyOccurrence.NormalizePath(mainAssemblyPath);
            if (!AssemblyOccurrence.HasExtension(path, ".asm"))
                throw new ArgumentException("A fő összeállításnak ASM fájlnak kell lennie.", nameof(mainAssemblyPath));

            var documents = application.Documents;
            object openDocument = FindOpenDocument(documents, path);
            dynamic document = openDocument;
            bool openedHere = false;
            try
            {
                if (document == null)
                {
                    if (!File.Exists(path))
                        throw new FileNotFoundException("A fő összeállítás nem található.", path);
                    document = documents.Open(path);
                    openedHere = true;
                    application.DoIdle();
                }

                // A dinamikus tagokat a telepített Solid Edge 2023 Assembly típuskönyvtára definiálja.
                var branch = new HashSet<string>(PathComparer) { path };
                var warnings = new List<string>();
                var children = ReadChildren((object)document.Occurrences, path, branch, topLevel: true,
                    occurrenceDetails: occurrenceDetails, position: "", warnings: warnings);
                return AssemblyReport.Create(new AssemblyOccurrence(path, children), warnings);
            }
            finally
            {
                if (openedHere && document != null)
                {
                    document.Close(false);
                    application.DoIdle();
                }
            }
        }

        private static object FindOpenDocument(SolidEdgeFramework.Documents documents, string path)
        {
            for (int i = 1; i <= documents.Count; i++)
            {
                dynamic document = documents.Item(i);
                string fullName = document.FullName;
                if (!string.IsNullOrEmpty(fullName) && Path.IsPathRooted(fullName) &&
                    PathComparer.Equals(Path.GetFullPath(fullName), path))
                    return document;
            }
            return null;
        }

        private static List<AssemblyOccurrence> ReadChildren(object collection, string parentPath,
            HashSet<string> branch, bool topLevel, List<string> occurrenceDetails, string position, List<string> warnings)
        {
            dynamic occurrences = collection;
            int count = occurrences.Count;
            var children = new List<AssemblyOccurrence>(count);
            for (int i = 1; i <= count; i++)
            {
                string path;
                dynamic occurrence;
                try
                {
                    occurrence = occurrences.Item(i);
                    path = topLevel ? occurrence.OccurrenceFileName : occurrence.SubOccurrenceFileName;
                }
                catch (COMException ex)
                {
                    throw new InvalidDataException($"Nem olvasható előfordulás: {parentPath}, {i}. komponens.", ex);
                }

                if (string.IsNullOrWhiteSpace(path))
                    throw new InvalidDataException($"Hiányzó komponensútvonal: {parentPath}, {i}. komponens.");

                bool isAssembly = AssemblyOccurrence.HasExtension(path, ".asm");
                if (!isAssembly && !AssemblyOccurrence.HasExtension(path, ".par") &&
                    !AssemblyOccurrence.HasExtension(path, ".psm"))
                    continue;

                path = AssemblyOccurrence.NormalizePath(path);
                if (!File.Exists(path))
                    throw new FileNotFoundException($"Az összeállítás komponense nem található ({parentPath}).", path);

                string itemPosition = position.Length == 0 ? i.ToString() : $"{position}.{i}";
                if (occurrenceDetails != null)
                    occurrenceDetails.Add(DescribeOccurrence((object)occurrence, topLevel, itemPosition, path, warnings));

                List<AssemblyOccurrence> nested = null;
                if (isAssembly)
                {
                    if (!branch.Add(path))
                        throw new InvalidDataException($"Ciklikus ASM hivatkozás: {path}");
                    try
                    {
                        nested = ReadChildren((object)occurrence.SubOccurrences, path, branch, topLevel: false,
                            occurrenceDetails: occurrenceDetails, position: itemPosition, warnings: warnings);
                    }
                    catch (COMException ex)
                    {
                        throw new InvalidDataException($"Az al-összeállítás nem járható be: {path}", ex);
                    }
                    finally
                    {
                        branch.Remove(path);
                    }
                }
                children.Add(new AssemblyOccurrence(path, nested));
            }
            return children;
        }

        private static string DescribeOccurrence(dynamic occurrence, bool topLevel, string position, string path, List<string> warnings)
        {
            try
            {
                bool isPatterned = occurrence.IsPatterned;
                bool isPatternItem = occurrence.IsPatternItem;
                dynamic source = topLevel ? occurrence : occurrence.ThisAsOccurrence;
                string referenceOnly = source == null ? "ismeretlen" : YesNo((bool)source.ReferenceOnly);
                bool excludedFromReports = topLevel ? !(bool)occurrence.IncludeInBom : (bool)occurrence.ExcludeFromReports;
                string detail = $"{position}  {path}  |  Mintázott: {YesNo(isPatterned)}  |  Mintaelem: {YesNo(isPatternItem)}" +
                    $"  |  Csak referencia: {referenceOnly}  |  Jelentésből kizárt: {YesNo(excludedFromReports)}";
                if (referenceOnly != "nem" || excludedFromReports)
                    warnings.Add(detail);
                return detail;
            }
            catch (Exception ex) when (ex is COMException || ex is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                string detail = $"{position}  {path}  |  Az előfordulási jelzők nem olvashatók: {ex.Message}";
                warnings.Add(detail);
                return detail;
            }
        }

        private static string YesNo(bool value) => value ? "igen" : "nem";
    }
}
