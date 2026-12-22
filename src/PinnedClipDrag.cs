using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ClipNest
{
    // Keep dragging entirely inside the list. No clipboard payload is offered to other apps.
    internal sealed class PinnedClipDrag
    {
        private readonly ListBox list;
        private readonly Border marker;
        private readonly Action<Guid, Guid> move;
        private readonly DispatcherTimer scrollTimer;
        private ListBoxItem source;
        private ScrollViewer scroller;
        private Point origin;
        private int sourceIndex, pinCount;
        private bool dragging;

        // Use the same coordinate source for routed events and timer-driven scrolling.
        internal Func<Point> PointerPosition { get; set; }

        internal PinnedClipDrag(ListBox list, Border marker, Action<Guid, Guid> move)
        {
            this.list = list;
            this.marker = marker;
            this.move = move;
            PointerPosition = () => Mouse.GetPosition(list);
            scrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
            scrollTimer.Tick += ScrollAtEdge;
            list.PreviewMouseLeftButtonDown += Press;
            list.PreviewMouseMove += Move;
            list.PreviewMouseLeftButtonUp += Release;
            list.LostMouseCapture += delegate { if (source != null && !source.IsMouseCaptured) Cancel(); };
            list.IsVisibleChanged += delegate { if (!list.IsVisible) Cancel(); };
        }

        private void Press(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 1) return; // Let the usual double-click copy action run.
            ListBoxItem item = ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) as ListBoxItem;
            ClipRow row = item == null ? null : item.Content as ClipRow;
            if (row == null || !row.CanReorder) return;

            item.IsSelected = true;
            item.Focus();
            // The ListBox has its own selection and auto-scroll behavior while it
            // owns capture. Capture the card itself so only this gesture scrolls.
            if (!item.CaptureMouse()) return;
            source = item;
            origin = PointerPosition();
            sourceIndex = list.Items.IndexOf(row);
            pinCount = list.Items.Cast<ClipRow>().TakeWhile(r => r.Entry.IsPinned).Count();
            // Handle the press before ListBox starts its own drag-to-select behavior.
            e.Handled = true;
        }

        private void Move(object sender, MouseEventArgs e)
        {
            if (source == null) return;
            e.Handled = true;
            Point point = PointerPosition();
            if (!dragging)
            {
                if (Math.Abs(point.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                dragging = true;
                source.Opacity = 0.55;
                list.Cursor = Cursors.SizeNS;
                for (DependencyObject parent = source; parent != null; parent = VisualTreeHelper.GetParent(parent))
                {
                    scroller = parent as ScrollViewer;
                    if (scroller != null) break;
                }
                if (scroller != null) scrollTimer.Start();
            }
            ShowDestination(point);
        }

        private void ScrollAtEdge(object sender, EventArgs e)
        {
            Point point = PointerPosition();
            if (!InsideList(point)) return;
            const double edge = 26;
            double step = point.Y < edge ? -12 : point.Y > list.ActualHeight - edge ? 12 : 0;
            if (step == 0) return;
            ListBoxItem last = Container(pinCount - 1);
            if (last == null) return;
            double remaining = last.TranslatePoint(new Point(0, last.ActualHeight), list).Y + 4 - list.ActualHeight;
            if (step > 0) step = Math.Min(step, Math.Max(0, remaining));
            if (step == 0) return;
            scroller.ScrollToVerticalOffset(scroller.VerticalOffset + step);
            list.UpdateLayout();
            ShowDestination(point);
        }

        private ListBoxItem Container(int index)
        {
            return list.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
        }

        private bool InsideList(Point point)
        {
            return point.X >= 0 && point.X < list.ActualWidth && point.Y >= 0 && point.Y < list.ActualHeight;
        }

        // Dropping on a card takes its slot. Moving up inserts before it, moving down after it.
        // At most 20 lightweight cards are laid out, including the ones beyond the viewport.
        private int ShowDestination(Point point)
        {
            marker.Visibility = Visibility.Collapsed;
            if (!InsideList(point)) return -1;
            for (int i = 0; i < pinCount; i++)
            {
                ListBoxItem card = Container(i);
                if (card == null) continue;
                Point top = card.TranslatePoint(new Point(), list);
                double gap = card.Margin.Bottom / 2;
                if (point.Y > top.Y + card.ActualHeight + gap) continue;
                if (i == sourceIndex || point.X < top.X || point.X > top.X + card.ActualWidth) return -1;
                double y = top.Y + (i < sourceIndex ? -gap : card.ActualHeight + gap);
                y = Math.Max(0, Math.Min(list.ActualHeight - marker.Height, y - marker.Height / 2));
                marker.Width = card.ActualWidth;
                marker.RenderTransform = new TranslateTransform(top.X, y);
                marker.Visibility = Visibility.Visible;
                return i;
            }
            return -1;
        }

        private void Release(object sender, MouseButtonEventArgs e)
        {
            if (source == null) return;
            e.Handled = true;
            int target = dragging ? ShowDestination(PointerPosition()) : -1;
            Guid id = ((ClipRow)source.Content).Entry.Id;
            Cancel();
            if (target >= 0) move(id, ((ClipRow)list.Items[target]).Entry.Id);
        }

        internal bool Cancel()
        {
            if (source == null) return false;
            scrollTimer.Stop();
            marker.Visibility = Visibility.Collapsed;
            if (dragging)
            {
                source.ClearValue(UIElement.OpacityProperty);
                list.ClearValue(FrameworkElement.CursorProperty);
            }
            ListBoxItem owner = source;
            source = null;
            scroller = null;
            dragging = false;
            if (owner.IsMouseCaptured) owner.ReleaseMouseCapture();
            return true;
        }
    }
}
