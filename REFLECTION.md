# Reflection

My own notes on the reasoning behind this project: why I chose what I chose, what I learned,
and what I would do differently.

## Why this project

The problem I wanted to solve was how to organise my roleplaying sessions in Foundry in a simple way.
At the moment I have one installation of Foundry, and it can only have one world active at a time. If a
world isn't the active one, nobody can access it.

With this solution I can easily spin up and administer multiple Foundry servers, choose which licence
each one uses and set the passwords to access them. It is mostly hands-off: the tool does the heavy
lifting of setting up a new instance of Foundry.

The tool is aimed at people who self-host Foundry, and specifically those who want to run multiple
worlds at the same time. There might be similar tools out there, but I didn't look into it. I usually
want to keep building on a tool and do more with it later, so it was easier to start from the beginning
and lay the foundation myself.

The project also suits a database course. The database isn't so complex that it becomes unmanageable,
but not so small that I would just be getting by easily. It came out of a real-world use case, and the
database reflects this with tables for backups, jobs and secure key storage.

I had another idea: an application for sensitive data, such as journals, that would stay on the user's
own computer. The course required MySQL, while that idea needed an SQLite file included with the
application. It wasn't feasible without major concessions to the design.

## Architecture choices

Blazor was my first choice because I'm primarily a C# developer, and I can read and understand the
frontend logic faster than with JavaScript. I have worked with JavaScript before, but I really like the
type safety in C#. With Blazor I get that without adding an extra layer like TypeScript.

The project is also easier to package, with a single entry point instead of a frontend talking to a
backend through an API. That makes communication between the application layers easier too. Packaging it
as a container was a conscious choice, so that it sits alongside the containers Foundry runs in. A
single compose file sets up the tool, which then starts more containers as needed. This makes the setup
much faster and less dependent on what kind of system it runs on.

Splitting the project gives a cleaner separation of layers. Web contains the frontend, Core handles the
business logic, Data handles storage access and Docker manages the Docker engine.

Since the focus is on the database, I used the repository pattern for data access. It defines an
interface for the CRUD operations, with a generic implementation that the entities share. When I need
more than a single entity, I can add specific implementations for joins and similar cases. The core code
doesn't know how the data is stored, so the database engine can be switched. That makes it possible to
move from a MySQL container to a simpler SQLite solution once the course is over.

The data access architecture was quite straightforward, and since I knew the switch between SQL engines
was coming, I could build that in from the start. The project was built code first, but with a clear
understanding of the database design before that. It wasn't a pure database-first approach: I worked out
the overall design of the database and then applied it through code first, rather than building out a few
tables at a time, which is more common in a purer code-first approach.

My usual approach is closer to that. As a software developer, I have agile working at the core of how I
plan things, which leaves room for change when it's needed. For another project I would probably go back
to it: build the tool, see what data I actually need to store, and repeat the process.

## Raw SQL vs LINQ

I added a LINQ implementation mostly because I'm more familiar with working code first, using LINQ as the
translator to get what I need from the tables, with C# classes representing them. The raw SQL queries are
there for the course, to show what real queries look like and how they are implemented in the project.
Once the project wraps up, I can go back to the tools in my tool belt that I know better.

Most of my experience writing SQL comes from working with WordPress and its MySQL database. It was mostly
limited to simpler queries such as selects and counts. Joins were rarer, and I mostly wrote them by trial
and error until I got the data I needed. LINQ came in when I moved from PHP to C#, where Entity Framework
lets me use C#'s built-in collection methods instead of writing SQL by hand.

As a developer, the easy answer for me is to use LINQ where it allows, and switch to SQL for more specific
use cases when the situation requires it. LINQ with Entity Framework also simplifies converting the data
when it is stored in or retrieved from the database, so I can focus on building the application rather
than managing the data.

I wouldn't say that LINQ hides anything from me when I work with the data, but having a raw query to
compare it with helps, because it shows what is actually sent to the database. It helps me see the
nuances, and what tools SQL offers if I need to write queries myself. Moving forward I will go back to
LINQ over raw SQL, mostly because of the speed it brings when building an application, and let database
administrators optimise queries when performance is a factor.

## MySQL vs SQLite

Using MySQL meant including another Docker image in the compose file, one I had to set up and connect to
for everything to work. This gives me confidence for later: if I want to add other tools as images, it
should be quite simple when the need arises.

Moving to SQLite is mostly about not relying on another service that has to be set up, kept working and,
in the long run, debugged if issues arise. SQLite is a single file that the application accesses, which
makes the setup much simpler. The amount of data being stored also isn't enough to warrant a fully fledged
database engine for this use case.

SQLite doesn't have any database users, just a connection string for accessing the data, which also reduces
the number of points where it could fail. Since the tool is self-hosted and should not be accessible from
outside the home network, the risk is considerably lower than for a system with multiple layers of
permissions and users.

Some specific code was needed to handle the differences in dialect between MySQL and SQLite. Since that
could be contained in each implementation behind an interface, it didn't affect the rest of the code.
Moving forward, I can easily switch to the more lightweight SQLite and know that the core application will
still work as expected.

If the tool grows, or has to be accessed from outside the network, a more robust solution with the security
MySQL can provide might be needed. Users in this case means the accounts that connect to the database, not
the people using the tool. In MySQL each connection can be limited to only the permissions it needs. MySQL
also handles larger amounts of data, so that might be a reason to switch back.

## Security (course criterion 13)

An SQL injection is when input from a user is dropped straight into the original query as an extension of
it. This lets the user write their own queries and inject them into the database. At best it opens up a
security breach, and at worst it leads to substantial data loss. The project prevents this with
parameterised queries: the user's text is sent separately from the SQL, so it is always treated as a value
and never run as a command.

Setting up two database users is a way to limit how much harm can be done to the database. The user that
handles migrations has to be allowed to change and even remove whole tables, so those intrusive commands
need to be kept within the system itself. The application therefore runs as a user with more limited
rights, mostly CRUD operations, which is still enough to make it functional.

A world is tightly tied to its instance, so if the instance is removed, the world goes too. A backup can
exist outside an instance, so it's important to keep its history. If we want to recover it, we know when it
was made and can follow the paper trail. A licence, in contrast, stands on its own and is only coupled to
an instance to let the software run. If an instance is removed, the licence remains and can be reused for
another one later.

A licence that is in use can't be deleted. It is what activates a Foundry instance and is required to keep
it running, so removing it would break the instance. The only way to free up the licence is to replace it
on the instance or delete the entire instance.

Since this tool handles sensitive data, it was important to protect that data in all layers of the
application. Encrypting the secrets in the database keeps outsiders from reading them in plain text if they
get access to the database or a copy of it. It doesn't protect against someone who also has the encryption
key, which is stored outside the database in the application's data volume. It's important to keep the two
separated, so a breach doesn't expose both at the same time.

I chose not to have a login, since the tool is meant for internal use on a computer that should only be
accessed within its own network. If the computer itself is compromised, the attacker has access to whatever
they want anyway. The important part is that the tool itself doesn't become an attack vector into the
system.

I think the weakest point is that it's run by users who might not know how to set it up securely and who,
in the worst case, expose it to the internet with no protection in between. A system can only be so secure,
and in the end it's a trade-off between ease of use and security. Here it leans towards ease of use, since
it's an internal tool.

## Trade-offs and risks

I think the biggest trade-off was replacing a known workflow with a new approach. That is needed to learn
new things and to understand when to use which approach. But it also cost time and energy, with a risk of
adding things to the project that might not be optimal. You don't know what you don't know, so some choices
are made with incomplete information.

The course required a complete database, with tables, foreign keys and so on, to show a fundamental
understanding of how it all fits together. My approach was to build out the whole database structure and
show in code that it works, even where the application only reads the data so far.

Giving a tool access to administer containers always comes with a certain risk, since deleting a server in
Planetarium also deletes its content. This goes back to the point about ease of use versus risk. The idea
is again that it should be used as an internal system and be restricted in that way, unless you know what
you are doing.

Setting up new Foundry servers depends on the image that felddy publishes. If the way to access it changes,
the tool can't set up new instances until a patch is made and published. The core functionality of
monitoring the servers that already exist should still work.

## What I learned

I already knew the more basic aspects of using an SQL server and querying it for data: SELECTs, foreign
keys and even transactions were familiar concepts. What I got a better grasp of was how joins work and what
the differences between them are. That will be helpful in the future, since I now know when to use which
join.

The hardest part was designing the database first, setting up all its rules before I had a clear
understanding of what I actually needed. A lot of the choices came from an idea of how I thought the system
would look, and from that what data I needed and how it was related.

This got a bit easier with an AI assistant that could guide me through the choices in front of me. I could
use it as a sounding board, let it challenge my assumptions and also challenge its assumptions about how
the system should be built. It helped me ease into designing the database first, rather than having to
think of everything at once, which I'm not used to when building an application.

## What I would do differently

I would limit the scope a bit more and reduce the number of tables to what the actual MVP needed, rather
than building out an almost finished database from the start. At the same time, doing so gave me a lot of
valuable experience, and it lets me choose a more appropriate scope if I use this approach again.

The table I still have doubts about is `jobs`: how it should be implemented and how it connects to the
backups. I will have to dig a little deeper into this and flesh out a solid plan for how these jobs should
work, once I have solid backup functionality in place.

The next step will without a doubt be to enable backups, just manual ones to begin with, and then being
able to restore the data when needed. That would also make it possible to clone instances. Duplicating an
adventure for additional groups, rather than setting it all up from the beginning, is a real time saver.
