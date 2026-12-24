// MA-ROUTE-PREFS (docs/specs/api-preferences.md; docs/port-notes/MA-ROUTE-PREFS.md): which preferences the OpenPMS API's savePreferences saves, and which stay with
// another operation, with the program or with a job. The words, types and boxes are those of docs/specs/api-preferences.tsv, which is in this assembly and which the
// API's own list is made from.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Api.PreferencesArea {
	///<summary>Who writes a preference once the area is routed.</summary>
	public enum PreferenceWay {
		///<summary>savePreferences.</summary>
		SavePreferences,
		///<summary>An operation that writes it with rows of its own (GetOperation): its window keeps its own way until that operation's area is routed.</summary>
		OtherOperation,
		///<summary>How the program itself reaches a database, the archive, Central Manager's own and an update in progress: the program, directly.</summary>
		StaysWithTheProgram,
		///<summary>The program or a job alone, with no one's choice: as today.</summary>
		ProgramAlone,
		///<summary>A name that is not in the list (a plug-in's row): as today.</summary>
		Unknown,
	}

	///<summary>A row of api-preferences.tsv, as far as the program uses it. Immutable.</summary>
	public sealed class PreferenceKey {
		public string Name { get; }
		///<summary>window, other or program.</summary>
		public string Kind { get; }
		///<summary>bool, int, long, double, enum, string, list, date, time or secret.</summary>
		public string Type { get; }
		public string Notes { get; }
		///<summary>What the window calls it, for a question. "" for one nobody sets in a window.</summary>
		public string Words { get; }

		public PreferenceKey(string name,string kind,string type,string notes,string words) {
			Name=name;
			Kind=kind;
			Type=type;
			Notes=notes;
			Words=words;
		}
	}

	public static class PreferenceKeys {
		public const string ResourceName="OpenPmsDentalBusiness.api-preferences.tsv";

		///<summary>The preferences another operation writes, with its operationId.</summary>
		private static readonly Dictionary<string,string> _dictOtherOperations=new Dictionary<string,string>(StringComparer.Ordinal) {
			{ nameof(PrefName.EasyHidePrinters),"useSimplePrinterSetup" },
			{ nameof(PrefName.AppointmentTypeShowPrompt),"replaceAppointmentTypes" },
			{ nameof(PrefName.AppointmentTypeShowWarning),"replaceAppointmentTypes" },
			{ nameof(PrefName.InsBlueBookAnonShareEnable),"saveInsBlueBookRules" },
			{ nameof(PrefName.InsBlueBookUsePlanNumOverride),"saveInsBlueBookRules" },
			{ nameof(PrefName.InsBlueBookAllowedFeeMethod),"saveInsBlueBookRules" },
			{ nameof(PrefName.AllowedFeeSchedsAutomate),"saveInsBlueBookRules" },
			{ nameof(PrefName.InsBlueBookUcrFeePercent),"saveInsBlueBookRules" },
			{ nameof(PrefName.CareCreditBatchProcessDateTime),"saveProgramLink" },
			{ nameof(PrefName.CareCreditBatchPullbackDateTime),"saveProgramLink" },
			{ nameof(PrefName.TransworldServiceTimeDue),"saveProgramLink" },
			{ nameof(PrefName.TransworldServiceSendFrequency),"saveProgramLink" },
			{ nameof(PrefName.TransworldPaidInFullBillingType),"saveProgramLink" },
			{ nameof(PrefName.HL7FolderOut),"saveProgramLink" },
			{ nameof(PrefName.HL7FolderIn),"saveProgramLink" },
			{ nameof(PrefName.FinanceChargeLastRun),"runFinanceCharges" },
			{ nameof(PrefName.BillingChargeLastRun),"runFinanceCharges" },
			{ nameof(PrefName.LateChargeLastRunDate),"runLateCharges" },
			{ nameof(PrefName.AccountingDepositAccounts),"saveAccountingSetup" },
			{ nameof(PrefName.AccountingIncomeAccount),"saveAccountingSetup" },
			{ nameof(PrefName.AccountingCashIncomeAccount),"saveAccountingSetup" },
			{ nameof(PrefName.AccountingLockDate),"setAccountingLockDate" },
			{ nameof(PrefName.PayPeriodIntervalSetting),"createPayPeriods" },
			{ nameof(PrefName.PayPeriodPayDay),"createPayPeriods" },
			{ nameof(PrefName.PayPeriodPayAfterNumberOfDays),"createPayPeriods" },
			{ nameof(PrefName.PayPeriodPayDateExcludesWeekends),"createPayPeriods" },
			{ nameof(PrefName.PayPeriodPayDateBeforeWeekend),"createPayPeriods" },
		};

		///<summary>The preferences that stay with the program, by the start of their names.</summary>
		private static readonly string[] _arrayStaysStarts=new[] { "ReadOnlyServer","ReportingServer","Replication","Archive" };
		///<summary>And by their names.</summary>
		private static readonly HashSet<string> _hashSetStays=new HashSet<string>(StringComparer.Ordinal) { nameof(PrefName.CentralManagerPassHash),
			nameof(PrefName.CentralManagerIsAutoLogon),nameof(PrefName.CentralManagerUseDynamicMode),nameof(PrefName.CentralManagerSecurityLock),nameof(PrefName.ConnGroupCEMT),
			nameof(PrefName.UpdateInProgressOnComputerName) };

		private static readonly Lazy<Dictionary<string,PreferenceKey>> _lazyKeys=new Lazy<Dictionary<string,PreferenceKey>>(ReadKeys);

		///<summary>Every preference of the list.</summary>
		public static IReadOnlyCollection<PreferenceKey> All {
			get {
				return _lazyKeys.Value.Values;
			}
		}

		///<summary>The preference's row in the list, null when it is not there.</summary>
		public static PreferenceKey? Find(string prefName) {
			return _lazyKeys.Value.TryGetValue(prefName,out PreferenceKey? preferenceKey) ? preferenceKey : null;
		}

		public static PreferenceWay GetWay(string prefName) {
			PreferenceKey? preferenceKey=Find(prefName);
			if(preferenceKey==null) {
				return PreferenceWay.Unknown;
			}
			if(_dictOtherOperations.ContainsKey(prefName)) {
				return PreferenceWay.OtherOperation;
			}
			if(_hashSetStays.Contains(prefName) || _arrayStaysStarts.Any(x => prefName.StartsWith(x,StringComparison.Ordinal))) {
				return PreferenceWay.StaysWithTheProgram;
			}
			return preferenceKey.Kind=="program" ? PreferenceWay.ProgramAlone : PreferenceWay.SavePreferences;
		}

		///<summary>The operation that writes a preference of OtherOperation; "" for any other.</summary>
		public static string GetOperation(string prefName) {
			return _dictOtherOperations.TryGetValue(prefName,out string? operationId) ? operationId : "";
		}

		///<summary>What a question calls the preference.</summary>
		public static string GetWords(string prefName) {
			string words=Find(prefName)?.Words??"";
			return words=="" ? prefName : words;
		}

		private static Dictionary<string,PreferenceKey> ReadKeys() {
			using Stream stream=typeof(PreferenceKeys).Assembly.GetManifestResourceStream(ResourceName)??throw new InvalidOperationException(ResourceName+" is missing.");
			using StreamReader streamReader=new StreamReader(stream,Encoding.UTF8);
			string[] arrayLines=streamReader.ReadToEnd().Split('\n').Select(x => x.TrimEnd('\r')).Where(x => x!="").ToArray();
			List<string> listColumns=arrayLines[0].Split('\t').ToList();
			int indexName=listColumns.IndexOf("PrefName");
			int indexKind=listColumns.IndexOf("Kind");
			int indexType=listColumns.IndexOf("Type");
			int indexNotes=listColumns.IndexOf("Notes");
			int indexWords=listColumns.IndexOf("Words");
			Dictionary<string,PreferenceKey> dictKeys=new Dictionary<string,PreferenceKey>(StringComparer.Ordinal);
			foreach(string line in arrayLines.Skip(1)) {
				string[] arrayCells=line.Split('\t');
				dictKeys.Add(arrayCells[indexName],new PreferenceKey(arrayCells[indexName],arrayCells[indexKind],arrayCells[indexType],arrayCells[indexNotes],arrayCells[indexWords]));
			}
			return dictKeys;
		}
	}
}
