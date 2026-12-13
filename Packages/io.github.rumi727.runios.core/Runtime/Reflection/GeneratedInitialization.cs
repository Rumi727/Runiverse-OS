#nullable enable
using System.Reflection;
using UnityEngine.Assemblies;

namespace RuniOS.Reflection
{
    /// <summary>
    /// Invokes the initialization methods that source generators emit into each assembly.<br/>
    /// 소스 생성기가 어셈블리마다 만든 초기화 메서드를 호출합니다.
    /// </summary>
    static class GeneratedInitialization
    {
        /// <summary>
        /// Invokes a static method of a generated type in every loaded assembly that contains the type.<br/>
        /// 생성된 타입이 있는 모든 로드된 어셈블리에서 해당 타입의 정적 메서드를 호출합니다.
        /// </summary>
        /// <param name="typeName">
        /// The full name of the generated type.<br/>
        /// 생성된 타입의 전체 이름입니다.
        /// </param>
        /// <param name="methodName">
        /// The name of the static method to invoke.<br/>
        /// 호출할 정적 메서드의 이름입니다.
        /// </param>
        public static void Invoke(string typeName, string methodName)
        {
            foreach (Assembly assembly in CurrentAssemblies.GetLoadedAssemblies())
            {
                // 한 어셈블리의 실패가 다른 어셈블리의 초기화를 막지 않게 합니다.
                try
                {
                    Type? type = assembly.GetType(typeName, false, false);
                    if (type == null)
                        continue;

                    MethodInfo method = type.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingMethodException(typeName, methodName);
                    method.Invoke(null, null);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }
    }
}
