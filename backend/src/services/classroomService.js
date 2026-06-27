const { google } = require('googleapis');

const classroomService = {
  // Pull all active coursework tasks across all listed user courses
  getUpcomingAssignments: async (tokens) => {
    try {
      const authInstance = new google.auth.OAuth2();
      authInstance.setCredentials(tokens);

      const classroom = google.classroom({ version: 'v1', auth: authInstance });
      
      // 1. Fetch courses where the user is a student or teacher
      const coursesResponse = await classroom.courses.list({
        courseStates: ['ACTIVE']
      });

      const courses = coursesResponse.data.courses || [];
      console.log(`[REMY Classroom] Found ${courses.length} active courses.`);

      let allWork = [];

      // 2. Fetch specific coursework items sequentially for active courses
      for (const course of courses) {
        try {
          const workResponse = await classroom.courses.courseWork.list({
            courseId: course.id,
            orderBy: 'dueDate asc'
          });
          
          if (workResponse.data.courseWork) {
            const courseTasks = workResponse.data.courseWork.map(item => ({
              ...item,
              courseName: course.name
            }));
            allWork = allWork.concat(courseTasks);
          }
        } catch (courseError) {
          // Gracefully continue if tracking fails on an isolated single course reference
          console.error(`[REMY Classroom Work Error] Failed for course ${course.id}:`, courseError.message);
        }
      }

      console.log(`[REMY Classroom] Collected ${allWork.length} total coursework items.`);
      return allWork;
    } catch (error) {
      console.error('[REMY Classroom Error] Global collection failed:', error.message);
      throw error;
    }
  }
};

module.exports = classroomService;
