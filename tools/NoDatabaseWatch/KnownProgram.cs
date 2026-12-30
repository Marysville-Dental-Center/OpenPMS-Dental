// What the watch knows of the program, by name: it is loaded before the program's assemblies, and into processes that have none of them. For tests only; it is no part of the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace NoDatabaseWatch {
	public enum Origin {
		///<summary>.NET, Windows Forms, the driver, the test runner.</summary>
		Framework,
		///<summary>The program's assemblies without windows.</summary>
		Program,
		///<summary>Those with windows.</summary>
		Window,
		///<summary>A test's.</summary>
		Other,
	}

	public static class KnownProgram {
		private const string NAME_BUSINESS="OpenPmsDentalBusiness";
		private static readonly HashSet<string> _hashSetWindows=new HashSet<string>(StringComparer.Ordinal) { "OpenPmsDental","WpfControlsOD","OpenPmsDentalGraph","ImagingCapture","ImagingDeviceManager","RdlViewer",
			"SparksToothChart" };
		private static readonly HashSet<string> _hashSetProgram=new HashSet<string>(StringComparer.Ordinal) { NAME_BUSINESS,"CodeBase","DataConnectionBase","ODCrypt","OpenPmsDentalStorage","OpenPmsDentalUpdater",
			"OpenPmsDentalDbSettings","OpenPmsDentalHL7","PasswordVaultWrapper","RdlEngine" };
		private static readonly string[] _arrayFramework=new[] { "System","Microsoft","mscorlib","netstandard","WindowsBase","UIAutomation","ReachFramework","Accessibility","MySqlConnector","testhost","MSTest","NoDatabaseWatch" };
		///<summary>The classes that are the way to the database, as in DatabaseGuard: who calls them asks.</summary>
		private static readonly HashSet<string> _hashSetConnection=new HashSet<string>(StringComparer.Ordinal) { "Db","DataCore","DbHelper","LargeTableHelper","DataConnectionCancelable","ReportsComplex","DataAction" };
		private static readonly ConcurrentDictionary<Assembly,Origin> _dictOrigins=new ConcurrentDictionary<Assembly,Origin>();
		private static MethodInfo? _methodFindTables;

		public static Origin GetOrigin(Assembly assembly) {
			return _dictOrigins.GetOrAdd(assembly,x => GetOrigin(x.GetName().Name??""));
		}

		public static Origin GetOrigin(string name) {
			if(_hashSetWindows.Contains(name)) {
				return Origin.Window;
			}
			if(_hashSetProgram.Contains(name)) {
				return Origin.Program;
			}
			return name.StartsWith("Presentation",StringComparison.Ordinal) || _arrayFramework.Any(x => name==x || name.StartsWith(x+".",StringComparison.Ordinal)) ? Origin.Framework : Origin.Other;
		}

		public static bool IsOfConnection(Type type) {
			while(type.DeclaringType!=null) {
				type=type.DeclaringType;
			}
			return type.Assembly.GetName().Name=="DataConnectionBase" || type.Namespace==NAME_BUSINESS+".Crud" || (type.Namespace==NAME_BUSINESS && _hashSetConnection.Contains(type.Name));
		}

		///<summary>"FormAdjust.Load" also for a lambda in it and for an async method, which are in classes that the compiler made.</summary>
		public static string GetName(MethodBase methodBase) {
			Type type=methodBase.DeclaringType!;
			string method=methodBase.Name;
			while(type.Name.StartsWith("<",StringComparison.Ordinal) && type.DeclaringType!=null) {
				method=type.Name.StartsWith("<>",StringComparison.Ordinal) ? method : type.Name;
				type=type.DeclaringType;
			}
			int end=method.IndexOf('>');
			return type.Name+"."+(method.StartsWith("<",StringComparison.Ordinal) && end>1 ? method.Substring(1,end-1) : method);
		}

		///<summary>The assembly of the tests in this process, or its own name.</summary>
		public static string NameOfProcess() {
			return AppDomain.CurrentDomain.GetAssemblies().Where(x => !x.IsDynamic).Select(x => x.GetName().Name??"").FirstOrDefault(x => x.EndsWith("Tests",StringComparison.Ordinal))
				??Assembly.GetEntryAssembly()?.GetName().Name??"process";
		}

		#region The switches
		///<summary>Looked up once: every command of a whole test run asks them.</summary>
		private sealed class Routing {
			public object[] Areas=Array.Empty<object>();
			public Type TypeArea=null!;
			///<summary>Of reading, and of saving: the test's own answer, and the build's list.</summary>
			public PropertyInfo[] FuncOverride=null!;
			public PropertyInfo[] ListAreas=null!;
		}

		private static Routing? _routing;

		private static Routing? GetRouting() {
			if(_routing!=null) {
				return _routing;
			}
			Assembly? assembly=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name==NAME_BUSINESS);
			Type? typeRouting=assembly?.GetType(NAME_BUSINESS+".Api.ApiRouting");
			if(typeRouting==null) {
				return null;
			}
			Type typeArea=assembly!.GetType(NAME_BUSINESS+".Api.ApiArea",throwOnError:true)!;
			return _routing=new Routing { TypeArea=typeArea,Areas=Enum.GetValues(typeArea).Cast<object>().ToArray(),
				FuncOverride=new[] { typeRouting.GetProperty("FuncIsReadRoutedOverride")!,typeRouting.GetProperty("FuncIsRoutedOverride")! },
				ListAreas=new[] { typeRouting.GetProperty("AreasReadInThisBuild")!,typeRouting.GetProperty("AreasInThisBuild")! } };
		}

		public static bool IsAnythingRead() {
			Routing? routing=GetRouting();
			if(routing==null) {
				return false;
			}
			return routing.FuncOverride[0].GetValue(null)==null ? ((IEnumerable)routing.ListAreas[0].GetValue(null)!).Cast<object>().Any() : routing.Areas.Any(x => IsOn(x,isRead:true));
		}

		///<summary>Whether the test, or without it the build, has the area on. isRead: for reading, else for saving.</summary>
		public static bool IsOn(object apiArea,bool isRead) {
			Routing routing=GetRouting()!;
			if(routing.FuncOverride[isRead ? 0 : 1].GetValue(null) is Delegate func) {
				return (bool)func.DynamicInvoke(apiArea)!;
			}
			return ((IEnumerable)routing.ListAreas[isRead ? 0 : 1].GetValue(null)!).Cast<object>().Contains(apiArea);
		}

		public static object ToArea(int number) {
			return Enum.ToObject(GetRouting()!.TypeArea,number);
		}
		#endregion The switches

		///<summary>The tables that a command names, by the program's own reader (DatabaseGuard). Null when it is not there.</summary>
		public static List<string>? FindTables(string statement) {
			_methodFindTables??=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name=="DataConnectionBase")?.GetType("DataConnectionBase.SqlTables")
				?.GetMethod("Find",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
			return _methodFindTables?.Invoke(null,new object[] { statement }) as List<string>;
		}
	}
}
