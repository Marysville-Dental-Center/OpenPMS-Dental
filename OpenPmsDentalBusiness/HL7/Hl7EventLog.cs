// The one writer of the HL7 interfaces into Windows' event log. A line there never stops a message: the log's source can be missing on a computer on which no HL7 service was installed, and making it needs an
// administrator. Numbers only, never a name or anything else of the message that says who somebody is.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Security;
using System.Text.RegularExpressions;
using CodeBase;

namespace OpenPmsDentalBusiness.HL7 {
	public static class Hl7EventLog {
		///<summary>Windows refuses an entry of more than 31,839 characters.</summary>
		private const int LENGTH_MAX=30000;
		///<summary>The folder of the program's own log for the lines that the event log didn't take.</summary>
		private const string FOLDER_LOG="HL7";
		private static readonly Regex _regexCode=new Regex(@"^[A-Za-z0-9.,_#+&:/^\-]{1,64}\z",RegexOptions.CultureInvariant);

		///<summary>Tests: takes the lines (source, text, type) in place of Windows' event log. Null in the program.</summary>
		public static Action<string,string,EventLogEntryType>? ActionWriteOverride { get; set; }

		///<summary>Tests: takes the lines that the event log refused, in place of the program's own log. Null in the program.</summary>
		public static Action<string>? ActionRefusedOverride { get; set; }

		///<summary>Never throws because of the log. source: null for that of the HL7 service. The path of a file that can't be read, filed or deleted may be in the text as it is: staff must find the file, and its name is the sender's or the service's own.</summary>
		public static void Write(string text,EventLogEntryType eventLogEntryType=EventLogEntryType.Information,string? source=null) {
			source??=ProgramNames.EventLogSourceHL7;
			if(text.Length>LENGTH_MAX) {
				text=text.Substring(0,LENGTH_MAX)+"...";
			}
			try {
				if(ActionWriteOverride!=null) {
					ActionWriteOverride(source,text,eventLogEntryType);
					return;
				}
				EventLog.WriteEntry(source,text,eventLogEntryType);
			}
			catch(Exception ex) when(ex is SecurityException || ex is InvalidOperationException || ex is Win32Exception || ex is ArgumentException) {
				WriteRefused(source+" ("+eventLogEntryType+"; not in the event log: "+ex.GetType().Name+"): "+text);
			}
		}

		private static void WriteRefused(string line) {
			if(ActionRefusedOverride!=null) {
				ActionRefusedOverride(line);
				return;
			}
			try {
				Logger.WriteLine(line,FOLDER_LOG);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ex.DoNothing();//neither log can be written, and the message goes on all the same
			}
		}

		///<summary>A code, an identifier or a tooth as the message has it. What cannot be one is not repeated: a sender can put any text into any field, a person's name or address too.</summary>
		public static string GetCode(string? value) {
			value??="";
			return value=="" || _regexCode.IsMatch(value) ? value : "("+value.Length+" characters that are no code)";
		}

		///<summary>What may be written of an error while a message is processed. The texts of the HL7 code have numbers only. Those of the database and of .NET can quote what they stumbled over, so only their kind
		///is told, with the place.</summary>
		public static string GetText(Exception exception) {
			bool isTextKnown=exception.GetType()==typeof(Exception) || exception.GetType()==typeof(ApplicationException) || exception is HL7RefusedException || exception is ODException || exception is SocketException
				|| exception is IOException || exception is UnauthorizedAccessException;
			return (isTextKnown ? exception.Message : exception.GetType().Name)+"\r\n"+exception.StackTrace;
		}
	}
}
