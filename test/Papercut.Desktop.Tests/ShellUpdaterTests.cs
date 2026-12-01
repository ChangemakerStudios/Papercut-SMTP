// Papercut
//
// Copyright © 2008 - 2012 Ken Robertson
// Copyright © 2013 - 2026 Jaben Cargman
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using AwesomeAssertions;

using NUnit.Framework;

namespace Papercut.Desktop.Tests;

[TestFixture]
public class ShellUpdaterTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void First_check_is_due()
    {
        ShellUpdater.IsCheckDue(DateTime.MinValue, Now).Should().BeTrue();
    }

    [Test]
    public void Not_due_within_the_interval()
    {
        ShellUpdater.IsCheckDue(Now - ShellUpdater.CheckInterval + TimeSpan.FromMinutes(1), Now).Should().BeFalse();
    }

    [Test]
    public void Due_once_the_interval_has_passed_on_the_wall_clock()
    {
        // e.g. the machine slept through most of it
        ShellUpdater.IsCheckDue(Now - TimeSpan.FromHours(30), Now).Should().BeTrue();
    }

    [Test]
    public void Due_when_the_clock_went_backwards()
    {
        ShellUpdater.IsCheckDue(Now + TimeSpan.FromHours(1), Now).Should().BeTrue();
    }
}
