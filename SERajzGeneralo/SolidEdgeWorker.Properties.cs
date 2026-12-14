using System;

namespace SERajzGeneralo
{
    public partial class SolidEdgeWorker
    {
        private string WriteCommentProperty(dynamic partDoc, WorkMode mode, int hossz, int szel, int vast,
            string filePath, out bool warning)
        {
            warning = false;
            string finalComment = "";
            try
            {
                dynamic propSets = partDoc.Properties;
                dynamic summaryInfo = propSets.Item(1);
                dynamic commentsProp = null;

                try { commentsProp = summaryInfo.Item("Comments"); } catch { }
                if (commentsProp == null) { try { commentsProp = summaryInfo.Item("Megjegyzés"); } catch { } }

                if (commentsProp == null)
                {
                    int count = summaryInfo.Count;
                    for (int i = 1; i <= count; i++)
                    {
                        try
                        {
                            dynamic prop = summaryInfo.Item(i);
                            string name = prop.Name?.ToString() ?? "";
                            if (name.Equals("Comments", StringComparison.OrdinalIgnoreCase) ||
                                name.Equals("Megjegyzés", StringComparison.OrdinalIgnoreCase))
                            {
                                commentsProp = prop;
                                break;
                            }
                        }
                        catch { }
                    }

                    if (commentsProp == null)
                    {
                        try { commentsProp = summaryInfo.Item(6); } catch { }
                    }
                }

                if (commentsProp == null)
                {
                    warning = true;
                    log($"{filePath} -> Figyelmeztetés: nem található a Megjegyzés (Comments) tulajdonság.");
                    return "";
                }

                string current = "";
                try { current = commentsProp.Value?.ToString()?.Trim() ?? ""; } catch { }

                if (mode == WorkMode.Lemez)
                {
                    finalComment = $"{hossz}x{szel}x{vast}";
                }
                else if (mode == WorkMode.Elem)
                {
                    int dashIndex = current.IndexOf('-');
                    if (dashIndex >= 0)
                    {
                        finalComment = current.Substring(0, dashIndex + 1) + hossz.ToString();
                    }
                    else if (!string.IsNullOrEmpty(current))
                    {
                        finalComment = current + "-" + hossz.ToString();
                    }
                    else
                    {
                        finalComment = "-" + hossz.ToString();
                    }
                }

                commentsProp.Value = finalComment;
                propSets.Save();
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(filePath, nameof(WriteCommentProperty), ex));
            }

            return finalComment;
        }
    }
}
