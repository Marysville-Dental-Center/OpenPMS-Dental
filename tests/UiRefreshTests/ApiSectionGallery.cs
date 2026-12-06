// API-0b (docs/specs/openpms-api-mode.md, section 3.9; docs/port-notes/API-0b.md): the gallery states ("<window>#<state>",
// FitGallery.FillSampleState) of the connection settings tool's OpenPMS API section and of Help > About's OpenPMS API box. Each state fills what the
// window's own code fills (Load, Test API, ShowApiSummary) with fictional values: example.com servers, a made-up fingerprint. Harness only: no
// database, no network, no certificate store.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using DataConnectionBase;

namespace UiRefreshTests {
	public static class ApiSectionGallery {
		public const string WINDOW_TOOL="OpenPmsDentalDbSettings.FormDbSettings";
		public const string WINDOW_ABOUT="OpenPmsDental.FormAbout";
		///<summary>The states, as the gallery lists them: no API address (password mode); tested and working; the server's certificate refused; the
		///API up but its database down; About with the API's summary.</summary>
		public static readonly string[] ArrayStates=new string[] { WINDOW_TOOL+"#api-none",WINDOW_TOOL+"#api-ok",WINDOW_TOOL+"#api-refused",
			WINDOW_TOOL+"#api-degraded",WINDOW_ABOUT+"#api",WINDOW_TOOL+"#ca-file",WINDOW_TOOL+"#ca-grouppolicy",WINDOW_TOOL+"#ca-none" };
		///<summary>CA-GPO (docs/specs/office-ca-from-group-policy.md): the line under the office CA file in each of its states, as ShowCaSource writes
		///it, with a made-up path, subject and thumbprint.</summary>
		public const string CaFileLine=@"Now: the file C:\Program Files\Open PMS - Dental\ConnectionSettings\office-ca.pem. A file chosen here replaces it.";
		public const string CaGroupPolicyLine="Now: from Group Policy: CN=Example Office CA (3F2A9C1E7B6D4A05C8E91F320D5B7A64E2C4F816).";
		public const string CaNoneLine="Now: none. Choose the office CA file, or have Group Policy add it to this computer's trusted roots.";
		///<summary>A made-up fingerprint, as DbSettingsApi.GetCertificateText shows one.</summary>
		public const string Sha256Sample="SHA-256 3f2a9c1e 7b6d4a05 c8e91f32 0d5b7a64 e2c4f816 9a3b5d07 41e6c2f9 8d0a7b13";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>The state's window; null for a window or state of another package.</summary>
		public static Control FillState(Control root,string window,string state) {
			if(window==WINDOW_ABOUT && state=="api") {
				List<string> listLines=new List<string> {
					"Server: Example API 1.0.0-draft",
					"Specification version: 1.0",
					"Practice time zone: America/Los_Angeles",
					"Areas of this version that use the API: none yet.",
				};
				Form form=root.FindForm()??(Form)root;
				form.GetType().GetMethod("ShowApiSummary",FLAGS).Invoke(form,new object[] { listLines });
				return root;
			}
			if(window!=WINDOW_TOOL || (!state.StartsWith("api-",StringComparison.Ordinal) && !state.StartsWith("ca-",StringComparison.Ordinal))) {
				return null;
			}
			Form formTool=root.FindForm()??(Form)root;
			SetText(formTool,"_textServer","db.example.com");
			SetText(formTool,"_textDatabase","opendental");
			SetText(formTool,"_textUser","opms_app");
			bool isCertificate=state!="api-none";
			((RadioButton)GetField(formTool,"_radioCertificate")).Checked=isCertificate;
			((RadioButton)GetField(formTool,"_radioPassword")).Checked=!isCertificate;
			SetText(formTool,"_labelCaCurrent",CaFileLine);
			SetText(formTool,"_labelCertificateCurrent",isCertificate ? "Now: CN=workstations.example.com, expires 11/29/2027." : "Now: none.");
			if(state.StartsWith("ca-",StringComparison.Ordinal)) {
				//CA-GPO: Use Group Policy is enabled only with a file set and a Group Policy root.
				Button butCaGroupPolicy=(Button)GetField(formTool,"_butCaGroupPolicy");
				switch(state) {
					case "ca-file":
						butCaGroupPolicy.Enabled=true;
						break;
					case "ca-grouppolicy":
						SetText(formTool,"_labelCaCurrent",CaGroupPolicyLine);
						butCaGroupPolicy.Enabled=false;
						break;
					case "ca-none":
						SetText(formTool,"_labelCaCurrent",CaNoneLine);
						butCaGroupPolicy.Enabled=false;
						break;
					default:
						throw new ArgumentException("No gallery state "+state+" for "+window+".");
				}
				SetText(formTool,"_textApiAddress","pms.example.com:8443");
				SetText(formTool,"_textApiCertificate",Sha256Sample);
				return root;
			}
			if(state=="api-none") {
				SetText(formTool,"_textApiAddress","");
				SetText(formTool,"_textApiCertificate","None: the OpenPMS API needs the client certificate (Client credential above), not a database password.");
				return root;
			}
			SetText(formTool,"_textApiAddress","pms.example.com:8443");
			SetText(formTool,"_textApiCertificate",Sha256Sample);
			ApiConnectionTestResult apiConnectionTestResult=new ApiConnectionTestResult();
			string lineConnected="Connected to pms.example.com:8443 over TLS 1.3: the server's certificate is from the office CA, and the server accepted "
				+"this computer's certificate.";
			switch(state) {
				case "api-ok":
					apiConnectionTestResult.IsOk=true;
					apiConnectionTestResult.ListLines.Add(lineConnected);
					apiConnectionTestResult.ListLines.Add("The OpenPMS API answers: its health is Ok.");
					break;
				case "api-refused":
					apiConnectionTestResult.ListLines.Add("The OpenPMS API server's certificate was refused: The server's certificate is not issued by the office CA.");
					break;
				case "api-degraded":
					apiConnectionTestResult.ListLines.Add(lineConnected);
					apiConnectionTestResult.ListLines.Add("The OpenPMS API answers, but its health is Degraded: a part it needs is not working: database (Down).");
					break;
				default:
					throw new ArgumentException("No gallery state "+state+" for "+window+".");
			}
			formTool.GetType().GetMethod("ShowApiTestResult",FLAGS).Invoke(formTool,new object[] { apiConnectionTestResult });
			return root;
		}

		private static object GetField(Control control,string name) {
			FieldInfo fieldInfo=control.GetType().GetField(name,FLAGS)??throw new InvalidOperationException(control.GetType().Name+" has no field "+name+".");
			return fieldInfo.GetValue(control);
		}

		private static void SetText(Control control,string name,string text) {
			((Control)GetField(control,name)).Text=text;
		}
	}
}
