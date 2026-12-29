// What a report prints and what its Export writes, without showing a window: for the tests that compare a report read in two ways.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Threading;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;

namespace OpenPmsTestsShared {
	public static class ReportPages {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;

		///<summary>Runs the report's queries. file: what Export writes. pages: one line for each page, a hash of its picture.</summary>
		public static (string file,string pages) Print(ReportComplex reportComplex) {
			(string file,string pages) printed=("","");
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("en-US");
					if(!reportComplex.SubmitQueries()) {
						throw new InvalidOperationException("The report's queries were not run.");
					}
					printed=PrintSubmitted(reportComplex);
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex is TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			exceptionDispatchInfo?.Throw();
			return printed;
		}

		///<summary>On a thread for windows; the queries were run.</summary>
		public static (string file,string pages) PrintSubmitted(ReportComplex reportComplex) {
			using FormReportComplex formReportComplex=new FormReportComplex(reportComplex);
			using StringWriter stringWriter=new StringWriter { NewLine="\r\n" };
			formReportComplex.WriteExport(stringWriter);
			foreach(QueryObject queryObject in reportComplex.ReportObjects.Cast<ReportObject>().OfType<QueryObject>()) {
				queryObject.CalculateRowHeights(true);
				queryObject.IsPrinted=false;
			}
			MethodInfo methodInfo=typeof(FormReportComplex).GetMethod("pd2_PrintPage",FLAGS)!;
			Size size=reportComplex.IsLandscape ? new Size(1100,850) : new Size(850,1100);
			List<string> listPages=new List<string>();
			bool hasMorePages=true;
			while(hasMorePages) {
				if(listPages.Count==50) {
					throw new InvalidOperationException("The report has no last page.");
				}
				using Bitmap bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format24bppRgb);
				bitmap.SetResolution(100,100);//a page as a printer has it, whatever the scaling of this computer's screen
				using(Graphics graphics=Graphics.FromImage(bitmap)) {
					graphics.Clear(Color.White);
					PrintPageEventArgs printPageEventArgs=new PrintPageEventArgs(graphics,new Rectangle(Point.Empty,size),new Rectangle(Point.Empty,size),new PageSettings(new PrinterSettings()));
					methodInfo.Invoke(formReportComplex,new object[] { formReportComplex,printPageEventArgs });
					hasMorePages=printPageEventArgs.HasMorePages;
				}
				string? folder=Environment.GetEnvironmentVariable("OPMS_REPORT_PAGES");//to look at them
				if(!string.IsNullOrEmpty(folder)) {
					bitmap.Save(Path.Combine(folder,Guid.NewGuid().ToString("N")+".png"));
				}
				using MemoryStream memoryStream=new MemoryStream();
				bitmap.Save(memoryStream,ImageFormat.Bmp);
				listPages.Add(Convert.ToHexString(SHA256.HashData(memoryStream.ToArray())));
			}
			return (stringWriter.ToString(),string.Join("\r\n",listPages));
		}
	}
}
