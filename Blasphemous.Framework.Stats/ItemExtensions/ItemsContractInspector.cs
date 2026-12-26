using System;
using System.Reflection;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Reflection-only checks for the Items pieces that the optional bridge consumes.
    /// This type deliberately has no compile-time references to the Items assembly.
    /// </summary>
    internal static class ItemsContractInspector
    {
        internal const string ItemsTypeNamespace = "Blasphemous.Framework.Items";
        internal const string ExpectedAssemblyName = "ItemFramework";
        internal const string RequiredHostBaseName = "Framework.Inventory.ObjectEffect";
        internal static readonly Version ExpectedAssemblyVersion = new Version(0, 2, 0, 0);

        private static readonly string[] TriggerNames =
        [
            "ModItemEffectOnEquip",
            "ModItemEffectOnAbility",
            "ModItemEffectOnPrayerUse",
            "ModItemEffectOnAcquire",
        ];

        internal static bool TryValidateIdentity(Assembly assembly, out string reason)
        {
            if (assembly == null)
            {
                reason = "Blasphemous.Framework.Items 0.2.0 (assembly ItemFramework, version 0.2.0.0) was not found.";
                return false;
            }

            AssemblyName name;
            try
            {
                name = assembly.GetName();
            }
            catch (Exception ex)
            {
                reason = "The identity of the installed Items assembly could not be read (" + ex.GetType().Name + ").";
                return false;
            }

            byte[] token = name.GetPublicKeyToken();
            string cultureName = name.CultureInfo == null ? null : name.CultureInfo.Name;
            bool sameIdentity = string.Equals(name.Name, ExpectedAssemblyName, StringComparison.OrdinalIgnoreCase)
                && ExpectedAssemblyVersion.Equals(name.Version)
                && string.IsNullOrEmpty(cultureName)
                && (token == null || token.Length == 0);

            if (!sameIdentity)
            {
                reason = "An incompatible Items assembly was loaded: found '"
                    + (name.Name ?? "<unnamed>") + "' version '" + (name.Version == null ? "<none>" : name.Version.ToString())
                    + "', culture '" + (cultureName ?? string.Empty) + "', public key token "
                    + (token == null || token.Length == 0 ? "empty" : BitConverter.ToString(token))
                    + "; required 'ItemFramework' version '0.2.0.0', neutral culture, unsigned.";
                return false;
            }

            reason = null;
            return true;
        }

        internal static bool TryValidateContract(
            Assembly assembly,
            out Type effectBaseType,
            out Type[] triggerBaseTypes,
            out Type hostType,
            out string reason)
        {
            effectBaseType = null;
            triggerBaseTypes = null;
            hostType = null;

            if (assembly == null)
            {
                reason = "No Items assembly is available for the C# extension contract probe.";
                return false;
            }

            Type effectType = assembly.GetType(ItemsTypeNamespace + ".ModItemEffect", false);
            if (effectType == null)
            {
                reason = "The Items authoring base type Blasphemous.Framework.Items.ModItemEffect is missing.";
                return false;
            }

            if (!IsPublicAbstractTopLevelClass(effectType))
            {
                reason = "Blasphemous.Framework.Items.ModItemEffect is not a public, abstract, non-generic class.";
                return false;
            }

            Type[] triggers = new Type[TriggerNames.Length];
            for (int index = 0; index < TriggerNames.Length; index++)
            {
                string fullName = ItemsTypeNamespace + "." + TriggerNames[index];
                Type trigger = assembly.GetType(fullName, false);
                if (trigger == null)
                {
                    reason = "The required Items trigger base " + fullName + " is missing.";
                    return false;
                }

                if (!IsPublicAbstractTopLevelClass(trigger) || trigger.BaseType != effectType)
                {
                    reason = "The Items trigger base " + fullName + " must be a public, abstract, non-generic class inheriting directly from ModItemEffect.";
                    return false;
                }

                triggers[index] = trigger;
            }

            if (!TryValidateProtectedMetadata(triggers, out reason))
            {
                return false;
            }

            hostType = assembly.GetType(ItemsTypeNamespace + ".ModItemEffectSystem", false);
            if (hostType == null)
            {
                reason = "The required internal host type Blasphemous.Framework.Items.ModItemEffectSystem is missing.";
                return false;
            }

            if (!hostType.IsClass || hostType.IsVisible || hostType.IsAbstract || hostType.IsSealed
                || hostType.IsNested || hostType.ContainsGenericParameters
                || hostType.DeclaringType != null)
            {
                reason = "Blasphemous.Framework.Items.ModItemEffectSystem must be an internal, concrete, non-generic top-level class.";
                return false;
            }

            string baseName;
            try
            {
                baseName = hostType.BaseType == null ? null : hostType.BaseType.FullName;
            }
            catch (Exception ex)
            {
                reason = "The base type of ModItemEffectSystem could not be resolved (" + ex.GetType().Name + ").";
                return false;
            }

            if (baseName != RequiredHostBaseName)
            {
                reason = "Blasphemous.Framework.Items.ModItemEffectSystem must inherit " + RequiredHostBaseName + ".";
                return false;
            }

            ConstructorInfo constructor = hostType.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
            if (constructor == null)
            {
                reason = "Blasphemous.Framework.Items.ModItemEffectSystem must expose a public parameterless constructor.";
                return false;
            }

            MethodInfo setEffect = hostType.GetMethod(
                "SetEffect",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { effectType },
                null);
            if (setEffect == null || setEffect.ReturnType != typeof(void) || setEffect.IsAbstract
                || setEffect.ContainsGenericParameters || setEffect.DeclaringType != hostType)
            {
                reason = "The required host member Blasphemous.Framework.Items.ModItemEffectSystem.SetEffect(Blasphemous.Framework.Items.ModItemEffect) is missing or is not a public instance void method.";
                return false;
            }

            effectBaseType = effectType;
            triggerBaseTypes = triggers;
            reason = null;
            return true;
        }

        private static bool TryValidateProtectedMetadata(Type[] triggers, out string reason)
        {
            reason = null;
            if (!TryValidateGetter(triggers[1], "AbilityName", typeof(string), ref reason)
                || !TryValidateGetter(triggers[1], "EffectTime", typeof(float), ref reason)
                || !TryValidateGetter(triggers[2], "EffectTime", typeof(float), ref reason)
                || !TryValidateGetter(triggers[2], "UsePrayerDurationModifier", typeof(bool), ref reason)
                || !TryValidateGetter(triggers[3], "ActivateOnce", typeof(bool), ref reason))
            {
                return false;
            }

            return true;
        }

        private static bool TryValidateGetter(Type trigger, string propertyName, Type returnType, ref string reason)
        {
            string member = trigger.FullName + "." + propertyName;
            PropertyInfo property = trigger.GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
            if (property == null)
            {
                reason = "The required protected metadata member " + member + " is missing.";
                return false;
            }

            MethodInfo getter = property.GetGetMethod(true);
            bool compatible = property.PropertyType == returnType
                && property.GetIndexParameters().Length == 0
                && property.GetSetMethod(true) == null
                && getter != null
                && getter.ReturnType == returnType
                && getter.GetParameters().Length == 0
                && getter.IsFamily
                && !getter.IsFamilyOrAssembly
                && getter.IsVirtual
                && getter.IsAbstract
                && !getter.IsStatic
                && !getter.ContainsGenericParameters
                && getter.DeclaringType == trigger;
            if (!compatible)
            {
                reason = "The required protected metadata getter " + member
                    + " must be an abstract, virtual, read-only protected property returning " + returnType.Name + " with no parameters.";
                return false;
            }

            return true;
        }

        private static bool IsPublicAbstractTopLevelClass(Type type)
        {
            return type.IsClass
                && type.IsAbstract
                && !type.IsSealed
                && type.IsVisible
                && !type.IsNested
                && type.DeclaringType == null
                && !type.IsGenericType
                && !type.IsGenericTypeDefinition
                && !type.ContainsGenericParameters;
        }
    }
}
