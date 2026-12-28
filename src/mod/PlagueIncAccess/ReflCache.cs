using System;
using System.Collections.Generic;
using System.Reflection;

namespace PlagueIncAccess;

public static class ReflCache
{
	private const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly Dictionary<(Type, string), FieldInfo> s_fields = new Dictionary<(Type, string), FieldInfo>();

	private static readonly Dictionary<(Type, string), PropertyInfo> s_props = new Dictionary<(Type, string), PropertyInfo>();

	private static readonly Dictionary<(Type, string), PropertyInfo> s_readableProps = new Dictionary<(Type, string), PropertyInfo>();

	private static readonly Dictionary<(Type, string, int), MethodInfo> s_methods = new Dictionary<(Type, string, int), MethodInfo>();

	public static FieldInfo Field(Type t, string name)
	{
		if (t == null)
		{
			return null;
		}
		(Type, string) key = (t, name);
		if (s_fields.TryGetValue(key, out var value))
		{
			return value;
		}
		value = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? t.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		s_fields[key] = value;
		return value;
	}

	public static PropertyInfo Prop(Type t, string name)
	{
		if (t == null)
		{
			return null;
		}
		(Type, string) key = (t, name);
		if (s_props.TryGetValue(key, out var value))
		{
			return value;
		}
		value = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? t.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		s_props[key] = value;
		return value;
	}

	public static PropertyInfo ReadableProp(Type t, string name)
	{
		if (t == null)
		{
			return null;
		}
		(Type, string) key = (t, name);
		if (s_readableProps.TryGetValue(key, out var value))
		{
			return value;
		}
		Type type = t;
		while (type != null)
		{
			PropertyInfo propertyInfo = null;
			try
			{
				propertyInfo = type.GetProperty(name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? type.GetProperty(name, BindingFlags.DeclaredOnly | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			}
			catch
			{
			}
			if (propertyInfo != null && propertyInfo.GetGetMethod(nonPublic: true) != null)
			{
				value = propertyInfo;
				break;
			}
			type = type.BaseType;
		}
		s_readableProps[key] = value;
		return value;
	}

	public static object ReadMember(object instance, string name)
	{
		if (instance == null)
		{
			return null;
		}
		Type type = instance.GetType();
		try
		{
			PropertyInfo propertyInfo = ReadableProp(type, name);
			if (propertyInfo != null)
			{
				return propertyInfo.GetValue(instance, null);
			}
		}
		catch
		{
		}
		try
		{
			FieldInfo fieldInfo = Field(type, name);
			if (fieldInfo != null)
			{
				return fieldInfo.GetValue(instance);
			}
		}
		catch
		{
		}
		return null;
	}

	public static MethodInfo Method(Type t, string name, int paramCount = -1)
	{
		if (t == null)
		{
			return null;
		}
		(Type, string, int) key = (t, name, paramCount);
		if (s_methods.TryGetValue(key, out var value))
		{
			return value;
		}
		if (paramCount < 0)
		{
			try
			{
				value = t.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			catch
			{
			}
			try
			{
				if (value == null)
				{
					value = t.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				}
			}
			catch
			{
			}
		}
		if (value == null)
		{
			MethodInfo[] methods = t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name == name && (paramCount < 0 || methodInfo.GetParameters().Length == paramCount))
				{
					value = methodInfo;
					break;
				}
			}
			if (value == null)
			{
				methods = t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (MethodInfo methodInfo2 in methods)
				{
					if (methodInfo2.Name == name && (paramCount < 0 || methodInfo2.GetParameters().Length == paramCount))
					{
						value = methodInfo2;
						break;
					}
				}
			}
		}
		s_methods[key] = value;
		return value;
	}

	public static T FieldValue<T>(object obj, string name)
	{
		if (obj == null)
		{
			return default(T);
		}
		FieldInfo fieldInfo = Field(obj.GetType(), name);
		if (fieldInfo == null)
		{
			return default(T);
		}
		try
		{
			return (fieldInfo.GetValue(obj) is T val) ? val : default(T);
		}
		catch
		{
			return default(T);
		}
	}
}
