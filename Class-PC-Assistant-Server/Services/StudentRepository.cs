using ClassroomControl.Wpf.Models;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ClassroomControl.Wpf.Services
{
    public sealed class StudentRepository
    {
        private readonly string _filePath;

        public StudentRepository(string baseDirectory)
        {
            _filePath = Path.Combine(baseDirectory, TeacherConfiguration.StudentsFileName);
        }

        public List<StudentRecord> Load()
        {
            if (!File.Exists(_filePath))
            {
                return new List<StudentRecord>();
            }

            var students = new List<StudentRecord>();
            foreach (var line in File.ReadAllLines(_filePath, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                var parts = line.Split('\t');
                if (parts.Length < 9)
                {
                    continue;
                }

                var student = new StudentRecord
                {
                    DeviceId = parts.ElementAtOrDefault(0) ?? string.Empty,
                    StudentName = parts.ElementAtOrDefault(1) ?? string.Empty,
                    HostName = parts.ElementAtOrDefault(2) ?? string.Empty,
                    IpAddress = parts.ElementAtOrDefault(3) ?? string.Empty,
                    Status = parts.ElementAtOrDefault(4) ?? "오프라인",
                    ControlState = parts.ElementAtOrDefault(5) ?? "정상",
                    InputLocked = parts.ElementAtOrDefault(6) == "1",
                    RemoteActive = parts.ElementAtOrDefault(7) == "1",
                    BroadcastActive = parts.ElementAtOrDefault(8) == "1"
                };
                student.RefreshControlState();
                students.Add(student);
            }

            return students;
        }

        public void Save(IEnumerable<StudentRecord> students)
        {
            var lines = students.Select(student =>
                string.Join("\t", new[]
                {
                    student.DeviceId ?? string.Empty,
                    student.StudentName ?? string.Empty,
                    student.HostName ?? string.Empty,
                    student.IpAddress ?? string.Empty,
                    student.Status ?? "오프라인",
                    student.ControlState ?? "정상",
                    student.InputLocked ? "1" : "0",
                    student.RemoteActive ? "1" : "0",
                    student.BroadcastActive ? "1" : "0"
                }));

            File.WriteAllLines(_filePath, lines, Encoding.UTF8);
        }
    }
}
