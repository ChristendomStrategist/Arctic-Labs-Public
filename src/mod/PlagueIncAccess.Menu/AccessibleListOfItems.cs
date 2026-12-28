using System;
using System.Collections.Generic;

namespace PlagueIncAccess.Menu;

public sealed class AccessibleListOfItems
{
	private readonly List<AccessibleItem> _items = new List<AccessibleItem>();

	private Predicate<AccessibleItem> _filter;

	private Comparison<AccessibleItem> _sort;

	private List<AccessibleItem> _viewCache;

	private bool _viewDirty = true;

	public string Name { get; }

	public IReadOnlyList<AccessibleItem> View
	{
		get
		{
			if (!_viewDirty && _viewCache != null)
			{
				return _viewCache;
			}
			_viewCache = new List<AccessibleItem>(_items.Count);
			foreach (AccessibleItem item in _items)
			{
				if (_filter == null || _filter(item))
				{
					_viewCache.Add(item);
				}
			}
			if (_sort != null)
			{
				_viewCache.Sort(_sort);
			}
			_viewDirty = false;
			return _viewCache;
		}
	}

	public AccessibleListOfItems(string name)
	{
		Name = name;
	}

	public void Add(AccessibleItem item)
	{
		_items.Add(item);
		_viewDirty = true;
	}

	public void Clear()
	{
		_items.Clear();
		_viewDirty = true;
	}

	public void SetFilter(Predicate<AccessibleItem> filter)
	{
		_filter = filter;
		_viewDirty = true;
	}

	public void SetSort(Comparison<AccessibleItem> sort)
	{
		_sort = sort;
		_viewDirty = true;
	}
}
