// The gallery of OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): the setup windows of Podium, CareCredit and Transworld and HL7 Defs
// as FitGallery draws them. FitGallery runs no Load and has no database, so when OPMS_UI_OSVENDOR_GALLERY_STATE=filled the boxes are given
// fictional values (example.com and .test hosts) and the credential states the OpenPMS API would answer ("Set" with a date), as the windows
// show them once read; any other state leaves the window as its designer has it. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of OS-VENDOR's windows (FitGallery, after its sample content).</summary>
	public static class OsVendorGallery {
		public const string VARIABLE_STATE="OPMS_UI_OSVENDOR_GALLERY_STATE";
		public const string STATE_FILLED="filled";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>Each window's controls and the text they are given (a fictional practice's values; the secrets' boxes stay empty, as the
		///windows leave them).</summary>
		private static readonly Dictionary<string,string[][]> _dictTexts=new Dictionary<string,string[][]>(StringComparer.Ordinal) {
			["OpenPmsDental.FormPodiumSetup"]=new[] {
				new[] { "textIntegrationName","example-dental" },new[] { "textLocationID","loc-0101" },new[] { "labelAPITokenState","Set 2026-12-12" },
				new[] { "textApptSetComplete","5" },new[] { "textApptTimeArrived","" },new[] { "textApptTimeDismissed","" },
			},
			["OpenPmsDental.FormCareCreditSetup"]=new[] {
				new[] { "textMerchantNumberPractice","5348120000000001" },new[] { "labelClientIdState","Set 2026-12-12" },
				new[] { "labelClientSecretState","Set 2026-12-12" },new[] { "textApiBaseUrl","https://api.carecredit-sandbox.test/v1" },
				new[] { "textIhsBaseUrl","https://pages.carecredit-sandbox.test/" },new[] { "textPartnerCode","EXAMPLE42" },
				new[] { "textTokenPath","/oauth2/token" },new[] { "textPrefillPath","/patient-data/prefill" },
				new[] { "textPullbackPath","/patient-data/pullback/{refId}" },new[] { "textBatchPath","/patient-data/quickscreen-batch" },
				new[] { "textSessionParam","sid" },new[] { "labelConnectionStatus","Usable." },new[] { "textProcessTime","07:20" },
				new[] { "textPullbackTime","06:45" },
			},
			["OpenPmsDental.FormTransworldSetup"]=new[] {
				new[] { "textSftpAddress","sftp.example.com" },new[] { "textSftpPort","22" },new[] { "textSftpUsername","example-dental" },
				new[] { "labelSftpPasswordState","Set 2026-12-12" },new[] { "textClientIdAccelerator","EX0101" },
				new[] { "textClientIdCollection","EX0102" },new[] { "textUpdatesTimeOfDay","22:00" },
			},
			["OpenPmsDental.FormHL7Defs"]=new[] {
				new[] { "textSendingApp","Open PMS" },
			},
		};

		public static void Prepare(Control root,string window) {
			if(Environment.GetEnvironmentVariable(VARIABLE_STATE)!=STATE_FILLED || !_dictTexts.TryGetValue(window,out string[][]? arrayTexts)) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			foreach(string[] arrayText in arrayTexts) {
				Get(form,arrayText[0]).Text=arrayText[1];
			}
			if(window=="OpenPmsDental.FormCareCreditSetup") {
				Get(form,"labelMerchantClosedDescription").Visible=false;//the merchant number is open
			}
		}

		private static Control Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) as Control ?? throw new InvalidOperationException(name+" is not a control.");
		}
	}
}
