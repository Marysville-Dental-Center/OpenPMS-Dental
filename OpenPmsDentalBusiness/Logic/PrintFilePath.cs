// READS-FILES (docs/specs/api-practice-files.md): where a printer that is set up to print into a file writes it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>In the export folder of Data Paths (before, in the folder of the images). When this computer has no such folder, funcAsk asks the user.</summary>
	public static class PrintFilePath {
		///<summary>Blank when there is none: the user cancelled, nobody can be asked, or the printer's file extension is not one. funcAsk: gets a name and answers the path that the user chose, or "".
		///pathBefore: the file of the document before this one, whose folder is taken again.</summary>
		public static string Get(Printer printer,DateTime dateTime,Func<string,string>? funcAsk,string pathBefore="") {
			if(!printer.IsVirtualPrinter) {
				return "";
			}
			string fileName=dateTime.ToString("MM_dd_yy_H_mm_ss_fff",CultureInfo.InvariantCulture)+"."+printer.FileExtension;
			string folder=string.IsNullOrEmpty(pathBefore) ? PrefC.GetString(PrefName.ExportPath) : Path.GetDirectoryName(pathBefore)??"";
			if(!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)) {
				return StoredFiles.TryGetPath(folder,fileName,"PrinterNum "+printer.PrinterNum.ToString(CultureInfo.InvariantCulture))??"";
			}
			return PathInside.IsFileName(fileName) && funcAsk!=null ? funcAsk(fileName) : "";
		}
	}
}
