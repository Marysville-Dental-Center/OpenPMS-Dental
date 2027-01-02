// A sheet's layout as a file: what Setup, Forms and Notes, Sheets, Tools exports and imports. The web app's sheet editor writes and reads the same. A file can come from anybody: it is read as data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace OpenPmsDentalBusiness {
	public static class SheetDefFiles {
		///<summary>Of a file, in bytes. An old export can hold its pictures, and is still far smaller.</summary>
		private const long _lengthMax=50*1024*1024;

		///<summary>Throws InvalidDataException for a file that is no layout, and what opening a file throws.</summary>
		public static SheetDef Read(string path) {
			if(new FileInfo(path).Length>_lengthMax) {
				throw new InvalidDataException("The file is too large for a layout.");
			}
			using StreamReader streamReader=new StreamReader(path);
			//As XmlSerializer reads a TextReader by itself, but no file with a document type of its own (CLAUDE.md).
			using XmlTextReader xmlTextReader=new XmlTextReader(streamReader) { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,WhitespaceHandling=WhitespaceHandling.Significant,Normalization=true };
			SheetDef? sheetDef;
			try {
				sheetDef=(SheetDef?)new XmlSerializer(typeof(SheetDef)).Deserialize(xmlTextReader);
			}
			catch(InvalidOperationException ex) {//what is wrong with the XML is in it
				throw new InvalidDataException("The file is no layout.",ex);
			}
			if(sheetDef==null) {
				throw new InvalidDataException("The file is empty.");
			}
			sheetDef.SheetFieldDefs??=new List<SheetFieldDef>();
			return sheetDef;
		}

		///<summary>The line ends of a text are written as they are: read again, a return that stands in the file itself would be gone.</summary>
		public static void Write(string path,SheetDef sheetDef) {
			using StreamWriter streamWriter=new StreamWriter(path);
			using XmlWriter xmlWriter=XmlWriter.Create(streamWriter,new XmlWriterSettings { Indent=true,NewLineHandling=NewLineHandling.Entitize });
			new XmlSerializer(typeof(SheetDef)).Serialize(xmlWriter,sheetDef);
		}
	}
}
