using System;
using System.Collections.Generic;

namespace GlassPen
{
    // Each entry undoes one user action ; it returns false when there was nothing left to undo
    // (e.g. a note that has already been discarded), so the next entry is tried.
    class UndoStack
    {
        readonly Stack<Func<bool>> entries = new Stack<Func<bool>>();

        public void Push(Func<bool> undo) { entries.Push(undo); }
        public void Clear() { entries.Clear(); }

        public void Undo()
        {
            while (entries.Count > 0)
                if (entries.Pop()())
                    return;
        }
    }
}
